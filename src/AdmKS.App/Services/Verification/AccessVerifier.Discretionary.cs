// ============================================================================
// Файл: Services/Verification/AccessVerifier.Discretionary.cs
// Призначення: ПЕРЕВІРКА ПРАВИЛ ДИСКРЕЦІЙНОГО РОЗМЕЖУВАННЯ ДОСТУПУ (Лаб. №3, п. 5–6) —
// друга частина класу AccessVerifier.
//
//   1) VerifyAclIntegrity()     — у кожного ресурсу є власник; записи матриці посилаються
//                                 на існуючих користувачів; права відповідають типу файлу;
//   2) VerifyRuleEffectiveness() (спільна з Лаб. №2) — реальні спроби кожного користувача
//                                 до кожного ресурсу ЗАРАЗ; очікуваний результат —
//                                 ExpectedDiscretionary();
//   3) VerifyTimeRestrictions() — для кожного права з обмеженням за часом: реальна спроба
//                                 через монітор у моменти ВСЕРЕДИНІ проміжку, ДО початку,
//                                 у момент закінчення і в заборонений день тижня
//                                 (час монітора на мить підміняється);
//   4) VerifyAclProtection()    — не власник не може надати собі права, звичайний
//                                 користувач не може змінити технологію, мандатні функції
//                                 не працюють при дискреційній технології.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Services;

public sealed partial class AccessVerifier
{
    /// <summary>Текст комірки матриці: «r, w; Пн–Пт 08:00–18:00» або «немає прав».</summary>
    private static string AclText(Resource resource, string userName) =>
        resource.FindAclEntry(userName) is { } e
            ? e.Rights.ToShortCode() + (e.Time is { } t ? $"; {t}" : "")
            : "немає прав";

    /// <summary>
    /// Очікуваний результат, обчислений НЕЗАЛЕЖНО від монітора звернень — безпосередньо
    /// за коміркою матриці: операція визначена для типу, право є, момент потрапляє
    /// у дозволені дні та години.
    /// </summary>
    private static bool ExpectedDiscretionary(User user, Resource resource, AccessOperation operation, DateTime moment)
    {
        bool applicable = resource.Kind == ResourceKind.Executable
            ? operation == AccessOperation.Execute
            : operation is AccessOperation.Read or AccessOperation.Write;
        var entry = resource.Acl.FirstOrDefault(e => string.Equals(e.UserName, user.UserName, StringComparison.OrdinalIgnoreCase));
        if (!applicable || entry is null)
            return false;

        int need = operation switch { AccessOperation.Read => 1, AccessOperation.Write => 2, _ => 4 };
        if (((int)entry.Rights & need) == 0)
            return false;

        if (entry.Time is not { } t)
            return true;

        bool dayOk = t.Days.Count == 0 || t.Days.Contains(moment.DayOfWeek);
        if (t.From is not { } f || t.To is not { } e)
            return dayOk;   // години не обмежено — уся доба дозволеного дня

        int now = moment.Hour * 60 + moment.Minute, from = (int)f.TotalMinutes, to = (int)e.TotalMinutes;
        bool timeOk = from <= to ? now >= from && now < to : now >= from || now < to;
        return dayOk && timeOk;
    }

    // ------------------------------------------------------------------------
    // 1. Цілісність матриці доступу
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyAclIntegrity()
    {
        const string group = "1. Цілісність матриці";
        var userNames = _access.GetUsers().Select(u => u.UserName).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var resource in OrderedResources())
        {
            yield return resource.Owner is { } owner && userNames.Contains(owner)
                ? new VerificationCheck(group, "—", resource.FileName, "власник ресурсу", "призначено", owner, CheckStatus.Passed)
                : new VerificationCheck(group, "—", resource.FileName, "власник ресурсу", "призначено",
                    "не призначено (правами керує лише адміністратор)", CheckStatus.Warning);

            yield return resource.Acl.Count > 0
                ? new VerificationCheck(group, "—", resource.FileName, "права в матриці", "є хоча б один запис",
                    $"записів: {resource.Acl.Count}", CheckStatus.Passed)
                : new VerificationCheck(group, "—", resource.FileName, "права в матриці", "є хоча б один запис",
                    "немає (доступ заборонено всім)", CheckStatus.Warning);

            foreach (var entry in resource.Acl)
            {
                bool userExists = userNames.Contains(entry.UserName);
                bool rightsOk = (entry.Rights & ~resource.Kind.ApplicableRights()) == DiscretionaryRight.None &&
                                (!entry.Rights.HasFlag(DiscretionaryRight.Write) || entry.Rights.HasFlag(DiscretionaryRight.Read));
                yield return new VerificationCheck(group, entry.UserName, resource.FileName, "комірка матриці",
                    "користувач існує, права відповідають типу",
                    $"{(userExists ? "користувач є" : "КОРИСТУВАЧА НЕМАЄ")}; {entry.Rights.ToShortCode()}" +
                    (entry.Time is { } t ? $"; {t}" : ""),
                    userExists && rightsOk ? CheckStatus.Passed : CheckStatus.Failed);
            }

            bool exists = _access.ResourceFileExists(resource);
            yield return new VerificationCheck(group, "—", resource.FileName, "файл у каталозі Data", "існує",
                exists ? "існує" : "відсутній", exists ? CheckStatus.Passed : CheckStatus.Failed);
        }
    }

    // ------------------------------------------------------------------------
    // 3. Обмеження за часом: реальні спроби в різні моменти часу
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyTimeRestrictions()
    {
        const string group = "3. Обмеження за часом";
        var users = _access.GetUsers().ToDictionary(u => u.UserName, StringComparer.OrdinalIgnoreCase);
        var realClock = _access.Clock;
        var today = realClock().Date;

        foreach (var resource in OrderedResources())
        {
            foreach (var entry in resource.Acl.Where(e => e.Time is not null).ToList())
            {
                if (!users.TryGetValue(entry.UserName, out var user))
                    continue;

                var t = entry.Time!;
                var operation = resource.Kind == ResourceKind.Executable
                    ? AccessOperation.Execute
                    : entry.Rights.HasFlag(DiscretionaryRight.Write) ? AccessOperation.Write : AccessOperation.Read;

                // Найближчий дозволений день тижня і найближчий заборонений (якщо такий є).
                var allowedDay = Enumerable.Range(0, 7).Select(i => today.AddDays(i))
                    .First(d => t.Days.Count == 0 || t.Days.Contains(d.DayOfWeek));
                DateTime? deniedDay = t.Days.Count == 0 ? null
                    : Enumerable.Range(0, 7).Select(i => (DateTime?)today.AddDays(i))
                        .FirstOrDefault(d => !t.Days.Contains(d!.Value.DayOfWeek));

                var moments = new List<(string Name, DateTime Moment)>();
                if (t.From is { } from && t.To is { } to)
                {
                    // Обмеження за годинами: межі проміжку.
                    moments.Add(("всередині проміжку", allowedDay + from + TimeSpan.FromMinutes(1)));
                    moments.Add(("за хвилину до початку", allowedDay + from - TimeSpan.FromMinutes(1)));
                    moments.Add(("у момент закінчення", allowedDay + to));
                }
                else
                {
                    // Лише за днями тижня: початок і кінець дозволеної доби.
                    moments.Add(("дозволений день, 00:00", allowedDay));
                    moments.Add(("дозволений день, 23:59", allowedDay + new TimeSpan(23, 59, 0)));
                }
                if (deniedDay is { } dd)
                    moments.Add(("у заборонений день", dd + (t.From ?? TimeSpan.FromHours(12)) + TimeSpan.FromMinutes(1)));

                foreach (var (name, moment) in moments)
                {
                    bool expected = ExpectedDiscretionary(user, resource, operation, moment);
                    (bool Allowed, string Text) actual;
                    try
                    {
                        // Реальна спроба через монітор звернень «у вказаний момент».
                        _access.Clock = () => moment;
                        actual = TryPerform(user.UserName, resource, operation);
                    }
                    finally
                    {
                        _access.Clock = realClock;
                    }

                    yield return new VerificationCheck(group, user.UserName,
                        $"{resource.FileName} ({entry.Rights.ToShortCode()}; {t})",
                        $"{operation.ToDisplayName()}: {name} ({TimeRestriction.MomentText(moment)})",
                        expected ? Allowed : Denied, actual.Text,
                        actual.Allowed == expected && !actual.Text.StartsWith("помилка") ? CheckStatus.Passed : CheckStatus.Failed);
                }
            }
        }
    }

    // ------------------------------------------------------------------------
    // 4. Захист матриці доступу
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyAclProtection()
    {
        const string group = "4. Захист матриці";

        // Звичайний користувач, який НЕ є власником ресурсу, намагається надати собі повні права.
        foreach (var resource in OrderedResources())
        {
            var outsider = _access.GetUsers().FirstOrDefault(u => !u.IsAdmin && !_access.CanManageAcl(u.UserName, resource));
            if (outsider is null)
                continue;

            string before = AclText(resource, outsider.UserName);
            var result = _access.SetAccessRights(outsider.UserName, resource.FileName, outsider.UserName,
                resource.Kind.ApplicableRights(), null);
            bool unchanged = AclText(resource, outsider.UserName) == before;
            yield return new VerificationCheck(group, outsider.UserName, resource.FileName, "надання собі прав (не власник)",
                "відмова, права не змінились",
                result.Success ? "права надано!" : $"відмова: {result.Message}",
                !result.Success && unchanged ? CheckStatus.Passed : CheckStatus.Failed);
            break;   // достатньо однієї перевірки
        }

        // Звичайний користувач не може змінити технологію розмежування.
        if (_access.GetUsers().FirstOrDefault(u => !u.IsAdmin) is { } plain)
        {
            var techBefore = _access.Technology;
            var result = _access.SetTechnology(plain.UserName, AccessControlTechnology.Mandatory);
            yield return new VerificationCheck(group, plain.UserName, "налаштування", "зміна технології розмежування",
                "відмова", result.Success ? "технологію змінено!" : $"відмова: {result.Message}",
                !result.Success && _access.Technology == techBefore ? CheckStatus.Passed : CheckStatus.Failed);
        }

        // Мандатні функції не працюють при дискреційній технології.
        var admin = _access.GetUsers().FirstOrDefault(u => u.IsAdmin);
        var anyResource = OrderedResources().FirstOrDefault();
        if (admin is not null && anyResource is not null)
        {
            var labelBefore = anyResource.Label;
            var result = _access.SetResourceLabel(admin.UserName, anyResource.FileName, SecurityLevel.Unclassified);
            yield return new VerificationCheck(group, admin.UserName, anyResource.FileName,
                "мандатна функція (зміна мітки) при дискреційній технології",
                "відмова", result.Success ? "мітку змінено!" : "відмова: функція недоступна",
                !result.Success && anyResource.Label == labelBefore ? CheckStatus.Passed : CheckStatus.Failed);
        }
    }
}
