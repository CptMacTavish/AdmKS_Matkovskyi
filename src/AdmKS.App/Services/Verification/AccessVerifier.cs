// ============================================================================
// Файл: Services/Verification/AccessVerifier.cs
// Призначення: ПЕРЕВІРКА КОРЕКТНОСТІ ТА ДІЄВОСТІ ПРАВИЛ (Лаб. №2–4) — спільне ядро.
//
//   • BuildMatrix()  — матриця доступу «користувачі × ресурси» за вибраною технологією;
//   • RunAll()       — автоматична перевірка; набір груп залежить від технології:
//       мандатна    — 1) цілісність міток, 2) дієвість правил, 3) захист міток,
//                     4) монітор звернень;
//       дискреційна — 1) цілісність матриці, 2) дієвість правил, 3) обмеження за часом,
//                     4) захист матриці, 5) монітор звернень;
//       рольова     — 1) цілісність ролей, 2) дієвість правил, 3) обмеження за часом,
//                     4) захист ролей, 5) монітор звернень.
//   Спільні групи (у цьому файлі):
//       • VerifyRuleEffectiveness() — для КОЖНОГО користувача, ресурсу й операції
//         виконується РЕАЛЬНА спроба через монітор звернень і порівнюється з
//         очікуваним результатом, обчисленим незалежно за формулою моделі;
//       • VerifyReferenceMonitor()  — незареєстрований файл і вихід за межі Data (..\)
//         блокуються.
//   Групи мандатної моделі — у AccessVerifier.Mandatory.cs,
//   дискреційної — у AccessVerifier.Discretionary.cs, рольової — у AccessVerifier.RoleBased.cs.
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
/// (перевірки мандатної моделі — у AccessVerifier.Mandatory.cs, дискреційної — у AccessVerifier.Discretionary.cs,
/// рольової — у AccessVerifier.RoleBased.cs).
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
    /// у дискреційній і рольовій — у порядку матриці (Schemes/SchemeResources.cs).
    /// </summary>
    private List<Resource> OrderedResources() =>
        _access.Technology == AccessControlTechnology.Mandatory
            ? _access.GetResources()
                .OrderBy(r => r.Label.HasValue ? (int)r.Label.Value : int.MaxValue)
                .ThenBy(r => r.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList()
            : _access.GetResources()
                .OrderBy(r => SchemeResources.OrderOf(r.FileName))
                .ThenBy(r => r.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList();

    /// <summary>Запускає всі групи перевірок вибраної технології.</summary>
    public VerificationReport RunAll()
    {
        _access.SynchronizeWithDataDirectory();
        var checks = new List<VerificationCheck>();
        if (_access.Technology == AccessControlTechnology.RoleBased)
        {
            // [Лаб. №4] Рольова модель.
            checks.AddRange(VerifyRoleIntegrity());
            checks.AddRange(VerifyRuleEffectiveness());
            checks.AddRange(VerifyRoleTimeRestrictions());
            checks.AddRange(VerifyRoleProtection());
            checks.AddRange(VerifyReferenceMonitor("5. Монітор звернень"));
        }
        else if (_access.Technology == AccessControlTechnology.Discretionary)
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
    // 2. Дієвість правил: реальні спроби доступу кожного користувача
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyRuleEffectiveness()
    {
        const string group = "2. Дієвість правил";
        var model = _access.AccessModel;
        var technology = _access.Technology;

        foreach (var user in _access.GetUsers())
        {
            foreach (var resource in OrderedResources())
            {
                foreach (var operation in Enum.GetValues<AccessOperation>())
                {
                    // Очікуваний результат — за формулою вибраної технології
                    // (дискреційна і рольова — на поточний момент часу).
                    var now = _access.Clock();
                    bool expected = technology switch
                    {
                        AccessControlTechnology.Discretionary => ExpectedDiscretionary(user, resource, operation, now),
                        AccessControlTechnology.RoleBased => ExpectedRoleBased(user, resource, operation, now),
                        _ => ExpectedAllowed(user, resource, operation, model),
                    };
                    var (actualAllowed, actualText) = TryPerform(user.UserName, resource, operation);

                    var status = actualAllowed == expected && !actualText.StartsWith("помилка")
                        ? CheckStatus.Passed
                        : CheckStatus.Failed;

                    var (subject, obj) = technology switch
                    {
                        AccessControlTechnology.Discretionary =>
                            (user.UserName, $"{resource.FileName} ({AclText(resource, user.UserName)})"),
                        AccessControlTechnology.RoleBased =>
                            ($"{user.UserName} ({RolesText(user.UserName)})", $"{resource.FileName} ({RolePermissionsText(resource, user.UserName)})"),
                        _ => ($"{user.UserName} ({user.Clearance.ToDisplayName()})", $"{resource.FileName} ({resource.Label.ToDisplayName()})"),
                    };

                    yield return new VerificationCheck(group, subject, obj,
                        operation.ToDisplayName(),
                        expected ? Allowed : Denied,
                        actualText,
                        status);
                }
            }
        }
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
    // 4. Монітор звернень: незареєстровані та сторонні файли недоступні
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyReferenceMonitor(string group = "4. Монітор звернень")
    {
        // Для перевірки беремо користувача з найвищим рівнем (у дискреційній і рольовій моделях — адміністратора):
        // навіть йому доступ має бути заборонено.
        var top = _access.GetUsers()
            .OrderByDescending(u => _access.Technology != AccessControlTechnology.Mandatory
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
                _access.Technology switch
                {
                    AccessControlTechnology.Discretionary => top.UserName,
                    AccessControlTechnology.RoleBased => $"{top.UserName} ({RolesText(top.UserName)})",
                    _ => $"{top.UserName} ({top.Clearance.ToDisplayName()})",
                }, target,
                AccessOperation.Read.ToDisplayName(), Denied, denied ? Denied : Allowed,
                denied ? CheckStatus.Passed : CheckStatus.Failed);
        }
    }
}
