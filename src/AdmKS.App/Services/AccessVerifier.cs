// ============================================================================
// Файл: Services/AccessVerifier.cs
// Призначення: ПЕРЕВІРКА КОРЕКТНОСТІ ТА ДІЄВОСТІ ПРАВИЛ (Лаб. №2, п. 4–5).
//
//   • BuildMatrix()  — матриця доступу «користувачі × ресурси»: для кожної пари
//                      показує, чи є повний доступ і чому;
//   • RunAll()       — автоматична перевірка, яка складається з 4 груп:
//       1) Цілісність міток — кожен користувач має рівень доступу, кожен ресурс —
//          мітку, файли ресурсів існують, у Data немає незареєстрованих файлів;
//       2) Дієвість правил — для КОЖНОГО користувача, ресурсу й операції
//          (перегляд, збереження, виконання) виконується РЕАЛЬНА спроба через
//          монітор звернень і порівнюється з очікуваним результатом, обчисленим
//          незалежно за формулою моделі;
//       3) Захист міток — звичайний користувач не може змінити мітку ресурсу
//          або підвищити собі рівень доступу;
//       4) Монітор звернень — незареєстрований файл і спроба вийти за межі Data
//          (..\) блокуються.
// Перевірка «збереження» записує у файл його ж поточний вміст, тому дані не змінюються;
// перевірка «виконання» лише перевіряє право, не запускаючи програму.
// ============================================================================

using AdmKS.Models;
using AdmKS.Security;

namespace AdmKS.Services;

/// <summary>Результат однієї перевірки.</summary>
public enum CheckStatus
{
    Passed,
    Failed,
    Warning,
}

/// <summary>Одна перевірка: група, що перевіряється, очікуваний і фактичний результат.</summary>
public sealed record VerificationCheck(
    string Group,
    string Subject,
    string Object,
    string Operation,
    string Expected,
    string Actual,
    CheckStatus Status);

/// <summary>Підсумок автоматичної перевірки.</summary>
public sealed record VerificationReport(IReadOnlyList<VerificationCheck> Checks, DateTime Time)
{
    public int Passed => Checks.Count(c => c.Status == CheckStatus.Passed);
    public int Failed => Checks.Count(c => c.Status == CheckStatus.Failed);
    public int Warnings => Checks.Count(c => c.Status == CheckStatus.Warning);

    /// <summary>Правила коректні й дієві, якщо немає жодної проваленої перевірки.</summary>
    public bool Success => Failed == 0;
}

/// <summary>
/// Матриця доступу: рядки — користувачі, стовпці — ресурси, клітинка —
/// обсяг прав («читання», «читання та редагування», «виконання» або «заборонено»).
/// </summary>
public sealed record AccessMatrix(
    IReadOnlyList<User> Users,
    IReadOnlyList<Resource> Resources,
    RightsDecision[,] Cells,
    AccessModelKind Model,
    AccessControlTechnology Technology,
    DateTime Moment);

/// <summary>
/// Функції перевірки коректності та дієвості правил розмежування доступу
/// ([Лаб. №3] перевірки дискреційної моделі — у файлі AccessVerifier.Discretionary.cs).
/// </summary>
public sealed partial class AccessVerifier
{
    private const string Allowed = "дозволено";
    private const string Denied = "заборонено";

    private readonly AccessControlService _access;

    public AccessVerifier(AccessControlService access) => _access = access;

    /// <summary>
    /// Будує матрицю доступу за вибраною технологією.
    /// [Лаб. №3] <paramref name="moment"/> — момент часу для дискреційної моделі (null — зараз).
    /// </summary>
    public AccessMatrix BuildMatrix(DateTime? moment = null)
    {
        _access.SynchronizeWithDataDirectory();
        var at = moment ?? _access.Clock();
        var users = _access.GetUsers().ToList();
        var resources = OrderedResources();
        var cells = new RightsDecision[users.Count, resources.Count];

        for (int u = 0; u < users.Count; u++)
            for (int r = 0; r < resources.Count; r++)
                cells[u, r] = _access.CheckRights(users[u].UserName, resources[r].FileName, at);

        return new AccessMatrix(users, resources, cells, _access.AccessModel, _access.Technology, at);
    }

    /// <summary>
    /// Ресурси для таблиць: у мандатній моделі — за міткою (від найнижчої до найвищої),
    /// у дискреційній — у порядку матриці (Document_1, Document_2, програма, зображення, Document_3).
    /// </summary>
    private List<Resource> OrderedResources() =>
        _access.Technology == AccessControlTechnology.Mandatory
            ? _access.GetResources()
                .OrderBy(r => r.Label.HasValue ? (int)r.Label.Value : int.MaxValue)
                .ThenBy(r => r.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList()
            : _access.GetResources()
                .OrderBy(r => DiscretionaryScheme.Owners.Keys.ToList().IndexOf(r.FileName) is var i and >= 0 ? i : int.MaxValue)
                .ThenBy(r => r.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList();

    /// <summary>Запускає всі групи перевірок вибраної технології.</summary>
    public VerificationReport RunAll()
    {
        _access.SynchronizeWithDataDirectory();
        var checks = new List<VerificationCheck>();
        if (_access.Technology == AccessControlTechnology.Discretionary)
        {
            // [Лаб. №3] Дискреційна модель.
            checks.AddRange(VerifyAclIntegrity());
            checks.AddRange(VerifyRuleEffectiveness());
            checks.AddRange(VerifyTimeRestrictions());
            checks.AddRange(VerifyAclProtection());
            checks.AddRange(VerifyReferenceMonitor("5. Монітор звернень"));
        }
        else
        {
            checks.AddRange(VerifyLabelIntegrity());
            checks.AddRange(VerifyRuleEffectiveness());
            checks.AddRange(VerifyLabelProtection());
            checks.AddRange(VerifyReferenceMonitor("4. Монітор звернень"));
        }
        return new VerificationReport(checks, DateTime.Now);
    }

    // ------------------------------------------------------------------------
    // 1. Цілісність міток: немає непомічених суб'єктів і об'єктів
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyLabelIntegrity()
    {
        const string group = "1. Цілісність міток";

        foreach (var user in _access.GetUsers())
        {
            yield return user.Clearance is { } level
                ? new VerificationCheck(group, user.UserName, "—", "рівень доступу", "призначено", level.ToDisplayName(), CheckStatus.Passed)
                // Без рівня користувач безпечний (доступ заборонено), але це потребує уваги адміністратора.
                : new VerificationCheck(group, user.UserName, "—", "рівень доступу", "призначено", "не призначено (доступ заборонено)", CheckStatus.Warning);
        }

        foreach (var resource in OrderedResources())
        {
            yield return resource.Label is { } label
                ? new VerificationCheck(group, "—", resource.FileName, "мітка конфіденційності", "призначено", label.ToDisplayName(), CheckStatus.Passed)
                : new VerificationCheck(group, "—", resource.FileName, "мітка конфіденційності", "призначено", "не призначено (доступ заборонено)", CheckStatus.Warning);

            bool exists = _access.ResourceFileExists(resource);
            yield return new VerificationCheck(group, "—", resource.FileName, "файл у каталозі Data", "існує",
                exists ? "існує" : "відсутній", exists ? CheckStatus.Passed : CheckStatus.Failed);
        }

        // Усі підтримувані файли каталогу Data мають бути зареєстровані в базі ресурсів.
        var unregistered = Directory.Exists(_access.DataDirectory)
            ? Directory.EnumerateFiles(_access.DataDirectory)
                .Select(Path.GetFileName)
                .Where(n => ResourceKinds.FromFileName(n!) is not null && _access.FindResource(n!) is null)
                .ToList()
            : [];
        yield return new VerificationCheck(group, "—", "каталог Data", "незареєстровані файли", "немає",
            unregistered.Count == 0 ? "немає" : string.Join(", ", unregistered),
            unregistered.Count == 0 ? CheckStatus.Passed : CheckStatus.Failed);
    }

    // ------------------------------------------------------------------------
    // 2. Дієвість правил: реальні спроби доступу кожного користувача
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyRuleEffectiveness()
    {
        const string group = "2. Дієвість правил";
        var model = _access.AccessModel;
        bool discretionary = _access.Technology == AccessControlTechnology.Discretionary;

        foreach (var user in _access.GetUsers())
        {
            foreach (var resource in OrderedResources())
            {
                foreach (var operation in Enum.GetValues<AccessOperation>())
                {
                    // Очікуваний результат — за формулою вибраної технології (дискреційна — на поточний момент).
                    bool expected = discretionary
                        ? ExpectedDiscretionary(user, resource, operation, _access.Clock())
                        : ExpectedAllowed(user, resource, operation, model);
                    var (actualAllowed, actualText) = TryPerform(user.UserName, resource, operation);

                    var status = actualAllowed == expected && !actualText.StartsWith("помилка")
                        ? CheckStatus.Passed
                        : CheckStatus.Failed;

                    yield return new VerificationCheck(group,
                        discretionary ? user.UserName : $"{user.UserName} ({user.Clearance.ToDisplayName()})",
                        discretionary ? $"{resource.FileName} ({AclText(resource, user.UserName)})"
                                      : $"{resource.FileName} ({resource.Label.ToDisplayName()})",
                        operation.ToDisplayName(),
                        expected ? Allowed : Denied,
                        actualText,
                        status);
                }
            }
        }
    }

    /// <summary>
    /// Очікуваний результат, обчислений НЕЗАЛЕЖНО від монітора звернень —
    /// безпосередньо за означенням моделі з теоретичних відомостей:
    ///   • для .exe повний доступ = виконання, для інших файлів = перегляд + збереження;
    ///   • ієрархічна модель: доступ, якщо рівень користувача ≥ мітки ресурсу;
    ///   • неієрархічна: доступ, якщо рівень користувача = мітці ресурсу;
    ///   • рівень користувача на один нижчий за мітку — лише перегляд (txt, png),
    ///     редагування і запуск .exe заборонені;
    ///   • без рівня або без мітки — доступ заборонено.
    /// </summary>
    private static bool ExpectedAllowed(User user, Resource resource, AccessOperation operation, AccessModelKind model)
    {
        bool applicable = resource.Kind == ResourceKind.Executable
            ? operation == AccessOperation.Execute
            : operation is AccessOperation.Read or AccessOperation.Write;

        if (!applicable || user.Clearance is null || resource.Label is null)
            return false;

        int subject = (int)user.Clearance.Value;
        int obj = (int)resource.Label.Value;
        bool full = model == AccessModelKind.Hierarchical ? subject >= obj : subject == obj;
        bool readOnly = obj - subject == 1 && operation == AccessOperation.Read;
        return full || readOnly;
    }

    /// <summary>
    /// Фактична спроба операції через монітор звернень.
    /// Повертає (true, «дозволено») або (false, «заборонено»), або помилку вводу-виводу.
    /// </summary>
    private (bool Allowed, string Text) TryPerform(string userName, Resource resource, AccessOperation operation)
    {
        try
        {
            switch (operation)
            {
                case AccessOperation.Read:
                    _access.ReadBytes(userName, resource.FileName, AccessControlService.SourceVerification);
                    break;

                case AccessOperation.Write:
                    // Записуємо у файл його ж поточний вміст: право перевіряється реально,
                    // а дані не змінюються. Поточний вміст читає сама перевірка (довірений компонент).
                    byte[] current = File.ReadAllBytes(_access.GetFullPath(resource.FileName));
                    _access.WriteBytes(userName, resource.FileName, current, AccessControlService.SourceVerification);
                    break;

                case AccessOperation.Execute:
                    _access.Execute(userName, resource.FileName, dryRun: true, AccessControlService.SourceVerification);
                    break;
            }
            return (true, Allowed);
        }
        catch (AccessDeniedException)
        {
            return (false, Denied);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (true, $"помилка: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------------
    // 3. Захист міток: змінювати мітки може лише адміністратор
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyLabelProtection()
    {
        const string group = "3. Захист міток";

        var nonAdmin = _access.GetUsers().FirstOrDefault(u => !u.IsAdmin);
        var resource = OrderedResources().FirstOrDefault();
        if (nonAdmin is null || resource is null)
        {
            yield return new VerificationCheck(group, "—", "—", "зміна мітки звичайним користувачем",
                "відмова", "немає звичайних користувачів або ресурсів для перевірки", CheckStatus.Warning);
            yield break;
        }

        // Спроба знизити мітку ресурсу до «Не таємно» (щоб отримати до нього доступ).
        var labelBefore = resource.Label;
        var labelResult = _access.SetResourceLabel(nonAdmin.UserName, resource.FileName, SecurityLevel.Unclassified);
        bool labelUnchanged = resource.Label == labelBefore;
        yield return new VerificationCheck(group, nonAdmin.UserName, resource.FileName, "зміна мітки ресурсу",
            "відмова, мітка не змінилась",
            labelResult.Success ? "зміну виконано!" : $"відмова: {labelResult.Message}",
            !labelResult.Success && labelUnchanged ? CheckStatus.Passed : CheckStatus.Failed);

        // Спроба підвищити собі рівень доступу до найвищого.
        var clearanceBefore = nonAdmin.Clearance;
        var clearanceResult = _access.SetUserClearance(nonAdmin.UserName, nonAdmin.UserName, SecurityLevel.SpecialImportance);
        bool clearanceUnchanged = nonAdmin.Clearance == clearanceBefore;
        yield return new VerificationCheck(group, nonAdmin.UserName, nonAdmin.UserName, "підвищення власного рівня доступу",
            "відмова, рівень не змінився",
            clearanceResult.Success ? "зміну виконано!" : $"відмова: {clearanceResult.Message}",
            !clearanceResult.Success && clearanceUnchanged ? CheckStatus.Passed : CheckStatus.Failed);
    }

    // ------------------------------------------------------------------------
    // 4. Монітор звернень: незареєстровані та сторонні файли недоступні
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyReferenceMonitor(string group = "4. Монітор звернень")
    {
        // Для перевірки беремо користувача з найвищим рівнем (у дискреційній моделі — адміністратора):
        // навіть йому доступ має бути заборонено.
        var top = _access.GetUsers()
            .OrderByDescending(u => _access.Technology == AccessControlTechnology.Discretionary
                ? (u.IsAdmin ? 1 : 0)
                : u.Clearance.HasValue ? (int)u.Clearance.Value : -1)
            .FirstOrDefault();
        if (top is null)
            yield break;

        foreach (string target in new[] { "Unregistered_File.txt", @"..\App\Database\users.json" })
        {
            bool denied;
            try
            {
                _access.ReadBytes(top.UserName, target, AccessControlService.SourceVerification);
                denied = false;
            }
            catch (AccessDeniedException)
            {
                denied = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                denied = false;
            }

            yield return new VerificationCheck(group,
                _access.Technology == AccessControlTechnology.Discretionary ? top.UserName : $"{top.UserName} ({top.Clearance.ToDisplayName()})", target,
                AccessOperation.Read.ToDisplayName(), Denied, denied ? Denied : Allowed,
                denied ? CheckStatus.Passed : CheckStatus.Failed);
        }
    }
}
