// ============================================================================
// Файл: Services/Verification/AccessVerifier.Mandatory.cs
// Призначення: ПЕРЕВІРКИ МАНДАТНОГО РОЗМЕЖУВАННЯ ДОСТУПУ (Лаб. №2, п. 4–5) —
// друга частина класу AccessVerifier.
//
//   1) VerifyLabelIntegrity()  — кожен користувач має рівень доступу, кожен ресурс —
//                                мітку, файли ресурсів існують, у Data немає
//                                незареєстрованих файлів;
//   •  ExpectedAllowed()       — очікуваний результат для групи «2. Дієвість правил»,
//                                обчислений НЕЗАЛЕЖНО за формулою моделі;
//   3) VerifyLabelProtection() — звичайний користувач не може змінити мітку ресурсу
//                                або підвищити собі рівень доступу.
// Спільні групи («2. Дієвість правил», «4. Монітор звернень») — у AccessVerifier.cs.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Services;

public sealed partial class AccessVerifier
{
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
}
