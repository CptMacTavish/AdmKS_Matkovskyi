// ============================================================================
// Файл: Security/MandatoryAccessPolicy.cs
// Призначення: ПРАВИЛА МАНДАТНОГО РОЗМЕЖУВАННЯ ДОСТУПУ (Лаб. №2) — «ядро»
// прийняття рішень. Тут немає роботи з файлами чи базою: лише логіка.
//
//   • Dominates()        — чи «домінує» рівень доступу суб'єкта над міткою об'єкта
//                          (дає ПОВНИЙ доступ):
//                            ієрархічна модель   — L(суб'єкта) ≥ L(об'єкта);
//                            неієрархічна модель — L(суб'єкта) = L(об'єкта);
//   • IsOneLevelBelow()  — чи рівень суб'єкта рівно на один нижчий за мітку
//                          (дає доступ ЛИШЕ НА ЧИТАННЯ, крім .exe);
//   • Decide()           — рішення для пари «користувач — ресурс — операція»
//                          з поясненням причини (дозволено / заборонено і чому);
//   • DecideRights()     — підсумковий обсяг прав: немає / читання / повний доступ;
//   • AccessDecision, RightsDecision, AccessRights — результати рішень.
// Правила застосовуються до ВСІХ користувачів, у тому числі до адміністраторів:
// адміністратор лише призначає мітки, але сам отримує доступ за своїм рівнем.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Security;

/// <summary>Рішення монітора звернень: дозволено чи ні та пояснення причини.</summary>
public sealed record AccessDecision(bool Allowed, string Reason)
{
    public static AccessDecision Allow(string reason) => new(true, reason);
    public static AccessDecision Deny(string reason) => new(false, reason);
}

/// <summary>Обсяг прав користувача на ресурс.</summary>
public enum AccessRights
{
    /// <summary>Доступ заборонено.</summary>
    None = 0,

    /// <summary>Лише читання (перегляд) — рівень користувача на один нижчий за мітку.</summary>
    ReadOnly = 1,

    /// <summary>Повний доступ: читання та редагування (для .exe — виконання).</summary>
    Full = 2,

    /// <summary>[Лаб. №3] Права надано, але зараз поза дозволеним часом — доступ заборонено.</summary>
    OutsideTime = 3,
}

/// <summary>
/// Підсумкове рішення про обсяг прав + пояснення (для матриці й таблиць).
/// [Лаб. №3] <paramref name="Text"/> — власний текст клітинки (дискреційна модель:
/// надані права r / w / e та обмеження за часом).
/// </summary>
public sealed record RightsDecision(AccessRights Rights, ResourceKind Kind, string Reason, string? Text = null)
{
    /// <summary>Чи є зараз хоч якийсь доступ (читання або повний).</summary>
    public bool Any => Rights is AccessRights.ReadOnly or AccessRights.Full;

    /// <summary>Чи доступ повний.</summary>
    public bool Full => Rights == AccessRights.Full;

    /// <summary>Текст для матриці: «читання», «читання та редагування», «виконання» або «заборонено».</summary>
    public string DisplayName => Text ?? Rights switch
    {
        AccessRights.Full => Kind == ResourceKind.Executable ? "виконання" : "читання та редагування",
        AccessRights.ReadOnly => "читання",
        AccessRights.OutsideTime => "поза дозволеним часом",
        _ => "заборонено",
    };
}

/// <summary>
/// Правила мандатного розмежування доступу:
///   • рівень користувача домінує над міткою → ПОВНИЙ доступ (усі операції типу ресурсу);
///   • рівень користувача на ОДИН нижчий за мітку → ЛИШЕ ЧИТАННЯ (txt, png);
///     виконання .exe в цьому випадку заборонене;
///   • в усіх інших випадках — доступ заборонено.
/// </summary>
public static class MandatoryAccessPolicy
{
    /// <summary>
    /// Перевіряє, чи рівень доступу суб'єкта домінує над міткою об'єкта
    /// у вибраній моделі (умова ПОВНОГО доступу).
    /// </summary>
    public static bool Dominates(SecurityLevel subjectLevel, SecurityLevel objectLabel, AccessModelKind model) =>
        model switch
        {
            // Ієрархічна модель: користувач з вищим або рівним рівнем отримує доступ.
            AccessModelKind.Hierarchical => subjectLevel >= objectLabel,

            // Неієрархічна модель: доступ лише при точному збігу рівня і мітки.
            AccessModelKind.NonHierarchical => subjectLevel == objectLabel,

            _ => false,
        };

    /// <summary>
    /// Чи рівень суб'єкта рівно на один нижчий за мітку об'єкта
    /// («Не таємно» → «Таємно», «Таємно» → «Цілком таємно», …).
    /// Така різниця дає доступ лише на читання.
    /// </summary>
    public static bool IsOneLevelBelow(SecurityLevel subjectLevel, SecurityLevel objectLabel) =>
        objectLabel.Rank() - subjectLevel.Rank() == 1;

    /// <summary>
    /// Приймає рішення щодо операції <paramref name="operation"/> користувача
    /// <paramref name="user"/> над ресурсом <paramref name="resource"/>.
    /// Порядок перевірок:
    ///   1) операція має бути визначена для типу ресурсу (наприклад, «виконання» — лише для .exe);
    ///   2) у користувача має бути призначений рівень доступу;
    ///   3) у ресурсу має бути призначена мітка конфіденційності;
    ///   4) рівень домінує над міткою → дозволено будь-яку операцію (повний доступ);
    ///   5) рівень на один нижчий за мітку → дозволено лише «перегляд» (і не для .exe).
    /// Якщо жодна умова доступу не виконується — заборонено («за замовчуванням заборонено»).
    /// </summary>
    public static AccessDecision Decide(User user, Resource resource, AccessOperation operation, AccessModelKind model)
    {
        if (!resource.Kind.FullAccessOperations().Contains(operation))
            return AccessDecision.Deny(
                $"Операція «{operation.ToDisplayName()}» не визначена для типу «{resource.Kind.ToDisplayName()}».");

        if (user.Clearance is not { } subjectLevel)
            return AccessDecision.Deny($"Користувачу «{user.UserName}» не призначено рівень доступу.");

        if (resource.Label is not { } objectLabel)
            return AccessDecision.Deny($"Ресурсу «{resource.FileName}» не призначено мітку конфіденційності.");

        string subject = subjectLevel.ToDisplayName();
        string obj = objectLabel.ToDisplayName();

        // Повний доступ.
        if (Dominates(subjectLevel, objectLabel, model))
        {
            string relation = subjectLevel == objectLabel ? "=" : ">";
            return AccessDecision.Allow($"Рівень доступу «{subject}» {relation} мітки «{obj}».");
        }

        // Рівень на один нижчий: лише читання (виконання .exe не дозволяється).
        if (IsOneLevelBelow(subjectLevel, objectLabel))
        {
            if (resource.Kind == ResourceKind.Executable)
                return AccessDecision.Deny(
                    $"Рівень доступу «{subject}» на один нижчий за мітку «{obj}»: дозволено лише читання, а запуск .exe заборонено.");

            return operation == AccessOperation.Read
                ? AccessDecision.Allow($"Лише читання: рівень доступу «{subject}» на один нижчий за мітку «{obj}».")
                : AccessDecision.Deny($"Лише читання: рівень доступу «{subject}» на один нижчий за мітку «{obj}», редагування заборонено.");
        }

        string reason = model == AccessModelKind.Hierarchical
            ? $"Рівень доступу «{subject}» нижчий за мітку «{obj}» більш ніж на один рівень."
            : $"Рівень доступу «{subject}» не дорівнює мітці «{obj}» і не нижчий за неї на один рівень (неієрархічна модель).";
        return AccessDecision.Deny(reason);
    }

    /// <summary>
    /// Підсумковий обсяг прав користувача на ресурс: повний доступ (усі операції типу
    /// дозволені), лише читання (дозволено тільки «перегляд») або немає доступу.
    /// Використовується для таблиць і матриці доступу.
    /// </summary>
    public static RightsDecision DecideRights(User user, Resource resource, AccessModelKind model)
    {
        var full = resource.Kind.FullAccessOperations()
            .Select(op => Decide(user, resource, op, model))
            .ToList();

        if (full.All(d => d.Allowed))
            return new RightsDecision(AccessRights.Full, resource.Kind,
                $"Повний доступ ({resource.Kind.FullAccessDescription()}). {full[0].Reason}");

        // Для .exe «перегляд» не визначено, тому тут вийде заборона — як і вимагає завдання.
        var read = Decide(user, resource, AccessOperation.Read, model);
        if (read.Allowed)
            return new RightsDecision(AccessRights.ReadOnly, resource.Kind, read.Reason);

        return new RightsDecision(AccessRights.None, resource.Kind, full.First(d => !d.Allowed).Reason);
    }

    /// <summary>Чи має користувач ПОВНИЙ доступ до ресурсу (усі операції його типу дозволені).</summary>
    public static AccessDecision DecideFullAccess(User user, Resource resource, AccessModelKind model)
    {
        var rights = DecideRights(user, resource, model);
        return new AccessDecision(rights.Full, rights.Reason);
    }
}
