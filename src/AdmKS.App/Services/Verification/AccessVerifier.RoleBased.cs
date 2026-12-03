// ============================================================================
// Файл: Services/Verification/AccessVerifier.RoleBased.cs
// Призначення: ПЕРЕВІРКА ПРАВИЛ РОЛЬОВОГО РОЗМЕЖУВАННЯ ДОСТУПУ (Лаб. №4, п. 5–6) —
// четверта частина класу AccessVerifier.
//
//   1) VerifyRoleIntegrity()      — ролі мають привілеї, привілеї посилаються на
//                                   зареєстровані ресурси й відповідають типу файлу,
//                                   ієрархія без циклів, кожен користувач має роль,
//                                   кожен ресурс доступний хоча б одній ролі;
//   2) VerifyRuleEffectiveness()  (спільна) — реальні спроби кожного користувача до
//                                   кожного ресурсу ЗАРАЗ; очікуваний результат —
//                                   ExpectedRoleBased() (незалежна формула);
//   3) VerifyRoleTimeRestrictions() — для кожної ролі з обмеженням за часом і кожного
//                                   її користувача: реальні спроби в моменти ВСЕРЕДИНІ
//                                   часу дії, ДО початку, у момент закінчення і в
//                                   заборонений день (час монітора на мить підміняється);
//   4) VerifyRoleProtection()     — звичайний користувач не може створити роль, призначити
//                                   собі роль чи змінити привілеї ролі; цикл в ієрархії
//                                   відхиляється; функції інших технологій не працюють.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Services;

public sealed partial class AccessVerifier
{
    /// <summary>Ролі користувача для таблиць: «Оператор, Дизайнер» або «без ролі».</summary>
    private string RolesText(string userName)
    {
        var roles = _access.GetUserRoles(userName);
        return roles.Count == 0 ? "без ролі" : string.Join(", ", roles.Select(r => r.Name));
    }

    /// <summary>Привілеї ролей користувача на ресурс: «Оператор: r, w; Дизайнер: r» або «немає прав».</summary>
    private string RolePermissionsText(Resource resource, string userName)
    {
        var parts = _access.GetUserRoles(userName)
            .Select(role => (role.Name, Rights: _access.GetEffectivePermissions(role.Name)
                .Where(p => string.Equals(p.FileName, resource.FileName, StringComparison.OrdinalIgnoreCase))
                .Aggregate(DiscretionaryRight.None, (acc, p) => acc | p.Rights)))
            .Where(x => x.Rights != DiscretionaryRight.None)
            .Select(x => $"{x.Name}: {x.Rights.ToShortCode()}")
            .ToList();
        return parts.Count == 0 ? "немає прав" : string.Join("; ", parts);
    }

    /// <summary>
    /// Очікуваний результат, обчислений НЕЗАЛЕЖНО від монітора звернень — безпосередньо
    /// за означенням рольової моделі: є роль користувача, яка (сама або через успадковані
    /// ролі) має потрібне право на ресурс і активна в момент <paramref name="moment"/>.
    /// </summary>
    private bool ExpectedRoleBased(User user, Resource resource, AccessOperation operation, DateTime moment)
    {
        bool applicable = resource.Kind == ResourceKind.Executable
            ? operation == AccessOperation.Execute
            : operation is AccessOperation.Read or AccessOperation.Write;
        if (!applicable)
            return false;

        int need = operation switch { AccessOperation.Read => 1, AccessOperation.Write => 2, _ => 4 };
        var allRoles = _access.GetRoles().ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);
        var assigned = _access.GetRoleAssignments()
            .Where(a => string.Equals(a.UserName, user.UserName, StringComparison.OrdinalIgnoreCase))
            .Select(a => a.RoleName);

        foreach (string roleName in assigned)
        {
            if (!allRoles.TryGetValue(roleName, out var role))
                continue;

            // Роль активна? (дні тижня + необов'язковий проміжок годин)
            bool active = true;
            if (role.Time is { } t)
            {
                bool dayOk = t.Days.Count == 0 || t.Days.Contains(moment.DayOfWeek);
                bool timeOk = true;
                if (t.From is { } f && t.To is { } e)
                {
                    int now = moment.Hour * 60 + moment.Minute, from = (int)f.TotalMinutes, to = (int)e.TotalMinutes;
                    timeOk = from <= to ? now >= from && now < to : now >= from || now < to;
                }
                active = dayOk && timeOk;
            }
            if (!active)
                continue;

            // Привілеї ролі та всіх успадкованих ролей (обхід у ширину).
            var queue = new Queue<string>([role.Name]);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (queue.Count > 0)
            {
                string name = queue.Dequeue();
                if (!seen.Add(name) || !allRoles.TryGetValue(name, out var r))
                    continue;
                if (r.Permissions.Any(p => string.Equals(p.FileName, resource.FileName, StringComparison.OrdinalIgnoreCase) &&
                                           ((int)p.Rights & need) != 0))
                    return true;
                foreach (string junior in r.Inherits)
                    queue.Enqueue(junior);
            }
        }
        return false;
    }

    // ------------------------------------------------------------------------
    // 1. Цілісність ролей
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyRoleIntegrity()
    {
        const string group = "1. Цілісність ролей";
        var roles = _access.GetRoles();
        var roleNames = roles.Select(r => r.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var userNames = _access.GetUsers().Select(u => u.UserName).ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (roles.Count == 0)
            yield return new VerificationCheck(group, "—", "—", "ролі в системі", "є хоча б одна роль",
                "ролей немає (доступ заборонено всім)", CheckStatus.Warning);

        foreach (var role in roles)
        {
            var effective = _access.GetEffectivePermissions(role.Name);
            yield return effective.Count > 0
                ? new VerificationCheck(group, role.Name, "—", "привілеї ролі", "є хоча б один",
                    $"власних: {role.Permissions.Count}, з успадкованими: {effective.Count}", CheckStatus.Passed)
                : new VerificationCheck(group, role.Name, "—", "привілеї ролі", "є хоча б один",
                    "немає (роль не дає доступу)", CheckStatus.Warning);

            foreach (var permission in role.Permissions)
            {
                var resource = _access.FindResource(permission.FileName);
                bool ok = resource is not null &&
                          (permission.Rights & ~resource.Kind.ApplicableRights()) == DiscretionaryRight.None &&
                          (!permission.Rights.HasFlag(DiscretionaryRight.Write) || permission.Rights.HasFlag(DiscretionaryRight.Read));
                yield return new VerificationCheck(group, role.Name, permission.FileName, "привілей ролі",
                    "ресурс зареєстровано, права відповідають типу",
                    resource is null ? "РЕСУРС НЕ ЗАРЕЄСТРОВАНО" : $"{permission.Rights.ToShortCode()} ({resource.Kind.ToDisplayName().ToLowerInvariant()})",
                    ok ? CheckStatus.Passed : CheckStatus.Failed);
            }

            if (role.Inherits.Count > 0)
            {
                bool exist = role.Inherits.All(roleNames.Contains);
                bool cycle = Security.RoleBasedAccessPolicy.CreatesCycle(role.Name, role.Inherits, _access.FindRole);
                yield return new VerificationCheck(group, role.Name, "ієрархія ролей", "успадковані ролі",
                    "існують, циклів немає", $"{string.Join(", ", role.Inherits)}{(exist ? "" : " — НЕ ІСНУЄ")}{(cycle ? " — ЦИКЛ" : "")}",
                    exist && !cycle ? CheckStatus.Passed : CheckStatus.Failed);
            }
        }

        foreach (var user in _access.GetUsers())
        {
            var roles2 = _access.GetUserRoles(user.UserName);
            yield return roles2.Count > 0
                ? new VerificationCheck(group, user.UserName, "—", "призначені ролі", "хоча б одна",
                    string.Join(", ", roles2.Select(r => r.Name)), CheckStatus.Passed)
                : new VerificationCheck(group, user.UserName, "—", "призначені ролі", "хоча б одна",
                    "не призначено (доступ заборонено)", CheckStatus.Warning);
        }

        foreach (var assignment in _access.GetRoleAssignments())
        {
            bool ok = userNames.Contains(assignment.UserName) && roleNames.Contains(assignment.RoleName);
            if (!ok)
                yield return new VerificationCheck(group, assignment.UserName, assignment.RoleName, "призначення ролі",
                    "користувач і роль існують", "посилання на неіснуючий запис", CheckStatus.Failed);
        }

        foreach (var resource in OrderedResources())
        {
            var granting = roles.Where(r => _access.GetEffectivePermissions(r.Name)
                .Any(p => string.Equals(p.FileName, resource.FileName, StringComparison.OrdinalIgnoreCase))).Select(r => r.Name).ToList();
            yield return granting.Count > 0
                ? new VerificationCheck(group, "—", resource.FileName, "ролі з привілеями", "хоча б одна",
                    string.Join(", ", granting), CheckStatus.Passed)
                : new VerificationCheck(group, "—", resource.FileName, "ролі з привілеями", "хоча б одна",
                    "немає (доступ заборонено всім)", CheckStatus.Warning);

            bool exists = _access.ResourceFileExists(resource);
            yield return new VerificationCheck(group, "—", resource.FileName, "файл у каталозі Data", "існує",
                exists ? "існує" : "відсутній", exists ? CheckStatus.Passed : CheckStatus.Failed);
        }
    }

    // ------------------------------------------------------------------------
    // 3. Обмеження за часом: реальні спроби в різні моменти часу
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyRoleTimeRestrictions()
    {
        const string group = "3. Обмеження за часом";
        var users = _access.GetUsers().ToDictionary(u => u.UserName, StringComparer.OrdinalIgnoreCase);
        var realClock = _access.Clock;
        var today = realClock().Date;

        foreach (var role in _access.GetRoles().Where(r => r.Time is not null))
        {
            var t = role.Time!;
            var effective = _access.GetEffectivePermissions(role.Name);

            // Найближчий дозволений і найближчий заборонений день тижня.
            var allowedDay = Enumerable.Range(0, 7).Select(i => today.AddDays(i))
                .First(d => t.Days.Count == 0 || t.Days.Contains(d.DayOfWeek));
            DateTime? deniedDay = t.Days.Count == 0 ? null
                : Enumerable.Range(0, 7).Select(i => (DateTime?)today.AddDays(i))
                    .FirstOrDefault(d => !t.Days.Contains(d!.Value.DayOfWeek));

            var moments = new List<(string Name, DateTime Moment)>();
            if (t.From is { } from && t.To is { } to)
            {
                moments.Add(("всередині часу дії", allowedDay + from + TimeSpan.FromMinutes(1)));
                moments.Add(("за хвилину до початку", allowedDay + from - TimeSpan.FromMinutes(1)));
                moments.Add(("у момент закінчення", allowedDay + to));
            }
            else
            {
                moments.Add(("дозволений день, 00:00", allowedDay));
                moments.Add(("дозволений день, 23:59", allowedDay + new TimeSpan(23, 59, 0)));
            }
            if (deniedDay is { } dd)
                moments.Add(("у заборонений день", dd + (t.From ?? TimeSpan.FromHours(12)) + TimeSpan.FromMinutes(1)));

            foreach (string member in _access.GetRoleMembers(role.Name))
            {
                if (!users.TryGetValue(member, out var user))
                    continue;

                // Один привілей ролі на кожен ресурс: найсильніша операція (e / w / r).
                foreach (var permission in effective.GroupBy(p => p.FileName, StringComparer.OrdinalIgnoreCase))
                {
                    var resource = _access.FindResource(permission.Key);
                    if (resource is null)
                        continue;
                    var rights = permission.Aggregate(DiscretionaryRight.None, (acc, p) => acc | p.Rights);
                    var operation = resource.Kind == ResourceKind.Executable
                        ? AccessOperation.Execute
                        : rights.HasFlag(DiscretionaryRight.Write) ? AccessOperation.Write : AccessOperation.Read;

                    foreach (var (name, moment) in moments)
                    {
                        bool expected = ExpectedRoleBased(user, resource, operation, moment);
                        (bool Allowed, string Text) actual;
                        try
                        {
                            _access.Clock = () => moment;   // реальна спроба «у вказаний момент»
                            actual = TryPerform(user.UserName, resource, operation);
                        }
                        finally
                        {
                            _access.Clock = realClock;
                        }

                        yield return new VerificationCheck(group, $"{user.UserName} ({RolesText(user.UserName)})",
                            $"{resource.FileName} (роль «{role.Name}»: {rights.ToShortCode()}; {t})",
                            $"{operation.ToDisplayName()}: {name} ({TimeRestriction.MomentText(moment)})",
                            expected ? Allowed : Denied, actual.Text,
                            actual.Allowed == expected && !actual.Text.StartsWith("помилка") ? CheckStatus.Passed : CheckStatus.Failed);
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------------------
    // 4. Захист ролей: керує ролями лише адміністратор
    // ------------------------------------------------------------------------
    public IEnumerable<VerificationCheck> VerifyRoleProtection()
    {
        const string group = "4. Захист ролей";
        var plain = _access.GetUsers().FirstOrDefault(u => !u.IsAdmin);
        var admin = _access.GetUsers().FirstOrDefault(u => u.IsAdmin);
        var anyRole = _access.GetRoles().FirstOrDefault();
        var anyResource = OrderedResources().FirstOrDefault();

        if (plain is not null)
        {
            // Створення ролі звичайним користувачем.
            const string probe = "Перевірка_несанкціонована";
            var created = _access.CreateRole(plain.UserName, probe, "", [], null);
            bool absent = _access.FindRole(probe) is null;
            yield return new VerificationCheck(group, plain.UserName, probe, "створення ролі (не адміністратор)",
                "відмова, роль не створено", created.Success ? "роль створено!" : $"відмова: {created.Message}",
                !created.Success && absent ? CheckStatus.Passed : CheckStatus.Failed);

            // Призначення собі ролі з найбільшими привілеями.
            var richest = _access.GetRoles()
                .OrderByDescending(r => _access.GetEffectivePermissions(r.Name).Count)
                .FirstOrDefault(r => !_access.GetUserRoles(plain.UserName).Contains(r));
            if (richest is not null)
            {
                var assigned = _access.AssignRole(plain.UserName, plain.UserName, richest.Name);
                bool unchanged = !_access.GetUserRoles(plain.UserName).Contains(richest);
                yield return new VerificationCheck(group, plain.UserName, richest.Name, "призначення собі ролі",
                    "відмова, ролі не змінились", assigned.Success ? "роль призначено!" : $"відмова: {assigned.Message}",
                    !assigned.Success && unchanged ? CheckStatus.Passed : CheckStatus.Failed);
            }

            // Розширення привілеїв своєї ролі.
            if (anyRole is not null && anyResource is not null)
            {
                string before = string.Join(",", anyRole.Permissions.Select(p => p.FileName + p.Rights));
                var changed = _access.SetRolePermission(plain.UserName, anyRole.Name, anyResource.FileName, anyResource.Kind.ApplicableRights());
                bool unchanged = string.Join(",", anyRole.Permissions.Select(p => p.FileName + p.Rights)) == before;
                yield return new VerificationCheck(group, plain.UserName, $"{anyRole.Name} → {anyResource.FileName}",
                    "зміна привілеїв ролі", "відмова, привілеї не змінились",
                    changed.Success ? "привілеї змінено!" : $"відмова: {changed.Message}",
                    !changed.Success && unchanged ? CheckStatus.Passed : CheckStatus.Failed);
            }
        }

        // Цикл в ієрархії: молодша роль не може успадкувати старшу.
        var senior = _access.GetRoles().FirstOrDefault(r => r.Inherits.Count > 0);
        if (admin is not null && senior is not null && _access.FindRole(senior.Inherits[0]) is { } junior)
        {
            var inheritsBefore = junior.Inherits.ToList();
            var result = _access.UpdateRole(admin.UserName, junior.Name, junior.Name, junior.Description,
                [.. junior.Inherits, senior.Name], junior.Time);
            bool unchanged = junior.Inherits.SequenceEqual(inheritsBefore);
            yield return new VerificationCheck(group, admin.UserName, $"{junior.Name} → {senior.Name}",
                "цикл в ієрархії ролей", "відмова, ієрархія не змінилась",
                result.Success ? "цикл створено!" : $"відмова: {result.Message}",
                !result.Success && unchanged ? CheckStatus.Passed : CheckStatus.Failed);
        }

        // Звичайний користувач не може змінити технологію розмежування.
        if (plain is not null)
        {
            var techBefore = _access.Technology;
            var result = _access.SetTechnology(plain.UserName, AccessControlTechnology.Discretionary);
            yield return new VerificationCheck(group, plain.UserName, "налаштування", "зміна технології розмежування",
                "відмова", result.Success ? "технологію змінено!" : $"відмова: {result.Message}",
                !result.Success && _access.Technology == techBefore ? CheckStatus.Passed : CheckStatus.Failed);
        }

        // Функції мандатної та дискреційної технологій не працюють при рольовій.
        if (admin is not null && anyResource is not null)
        {
            var labelBefore = anyResource.Label;
            var label = _access.SetResourceLabel(admin.UserName, anyResource.FileName, SecurityLevel.Unclassified);
            yield return new VerificationCheck(group, admin.UserName, anyResource.FileName,
                "мандатна функція (зміна мітки) при рольовій технології", "відмова",
                label.Success ? "мітку змінено!" : "відмова: функція недоступна",
                !label.Success && anyResource.Label == labelBefore ? CheckStatus.Passed : CheckStatus.Failed);

            int aclBefore = anyResource.Acl.Count;
            var acl = _access.SetAccessRights(admin.UserName, anyResource.FileName, admin.UserName, anyResource.Kind.ApplicableRights(), null);
            yield return new VerificationCheck(group, admin.UserName, anyResource.FileName,
                "дискреційна функція (надання прав) при рольовій технології", "відмова",
                acl.Success ? "права надано!" : "відмова: функція недоступна",
                !acl.Success && anyResource.Acl.Count == aclBefore ? CheckStatus.Passed : CheckStatus.Failed);
        }
    }
}
