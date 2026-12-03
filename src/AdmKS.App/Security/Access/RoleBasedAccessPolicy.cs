// ============================================================================
// Файл: Security/Access/RoleBasedAccessPolicy.cs
// Призначення: ПРАВИЛА РОЛЬОВОГО РОЗМЕЖУВАННЯ ДОСТУПУ (Лаб. №4) — рішення
// «дозволено / заборонено» за ролями користувача. Лише логіка: без файлів і вікон.
//
//   • EffectivePermissions() — привілеї ролі разом з УСПАДКОВАНИМИ від молодших
//                              ролей (обхід ієрархії; цикли не призводять до зациклення);
//   • CreatesCycle()         — чи утворить нова ієрархія цикл (роль успадковує сама себе);
//   • Decide()               — рішення для «користувач — ресурс — операція — момент»:
//       1) операція має бути визначена для типу ресурсу;
//       2) користувачу має бути призначено хоча б одну роль;
//       3) хоча б одна роль (з урахуванням успадкування) має потрібне право:
//          r — перегляд, w — редагування і збереження, e — виконання;
//       4) хоча б одна з таких ролей має бути АКТИВНОЮ зараз (обмеження за часом);
//   • DecideRights()         — підсумок для матриці: права, що діють зараз, і ролі,
//                              які їх дають.
// Користувач отримує ОБ'ЄДНАННЯ привілеїв усіх своїх активних ролей.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Security;

/// <summary>Правила рольового розмежування доступу.</summary>
public static class RoleBasedAccessPolicy
{
    /// <summary>
    /// Ефективні привілеї ролі: власні + успадковані (рекурсивно) від ролей зі списку Inherits.
    /// <paramref name="findRole"/> — пошук ролі за назвою.
    /// </summary>
    public static IReadOnlyList<EffectivePermission> EffectivePermissions(Role role, Func<string, Role?> findRole)
    {
        var result = new List<EffectivePermission>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var stack = new Stack<Role>();
        stack.Push(role);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (!visited.Add(current.Name))
                continue;   // роль уже враховано (захист від циклів і повторів)

            result.AddRange(current.Permissions.Select(p => new EffectivePermission(p.FileName, p.Rights, current.Name)));
            foreach (string junior in current.Inherits)
                if (findRole(junior) is { } juniorRole)
                    stack.Push(juniorRole);
        }
        return result;
    }

    /// <summary>
    /// Чи утворить цикл ієрархії ситуація, коли роль <paramref name="roleName"/>
    /// успадковуватиме ролі <paramref name="inherits"/>.
    /// </summary>
    public static bool CreatesCycle(string roleName, IEnumerable<string> inherits, Func<string, Role?> findRole)
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var stack = new Stack<string>(inherits);
        while (stack.Count > 0)
        {
            string name = stack.Pop();
            if (string.Equals(name, roleName, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!visited.Add(name) || findRole(name) is not { } role)
                continue;
            foreach (string junior in role.Inherits)
                stack.Push(junior);
        }
        return false;
    }

    /// <summary>Ролі, які дають користувачу право <paramref name="right"/> на ресурс (з урахуванням успадкування).</summary>
    private static List<(Role Role, EffectivePermission Permission)> RolesGranting(
        IReadOnlyList<Role> userRoles, Resource resource, DiscretionaryRight right, Func<string, Role?> findRole) =>
        userRoles
            .SelectMany(role => EffectivePermissions(role, findRole)
                .Where(p => string.Equals(p.FileName, resource.FileName, StringComparison.OrdinalIgnoreCase) && p.Rights.HasFlag(right))
                .Select(p => (role, p)))
            .ToList();

    /// <summary>
    /// Приймає рішення щодо операції користувача над ресурсом у момент <paramref name="moment"/>.
    /// <paramref name="userRoles"/> — ролі, призначені користувачу (UA).
    /// </summary>
    public static AccessDecision Decide(User user, Resource resource, AccessOperation operation,
                                        IReadOnlyList<Role> userRoles, Func<string, Role?> findRole, DateTime moment)
    {
        if (!resource.Kind.FullAccessOperations().Contains(operation))
            return AccessDecision.Deny(
                $"Операція «{operation.ToDisplayName()}» не визначена для типу «{resource.Kind.ToDisplayName()}».");

        if (userRoles.Count == 0)
            return AccessDecision.Deny($"Користувачу «{user.UserName}» не призначено жодної ролі.");

        var required = operation.RequiredRight();
        var granting = RolesGranting(userRoles, resource, required, findRole);
        if (granting.Count == 0)
            return AccessDecision.Deny(
                $"Жодна з ролей користувача ({RoleNames(userRoles)}) не має права «{required.ToShortCode()}» " +
                $"({operation.ToDisplayName()}) на «{resource.FileName}».");

        // Обмеження за часом: привілей діє, лише поки роль активна.
        var active = granting.FirstOrDefault(g => g.Role.IsActiveAt(moment));
        if (active.Role is null)
        {
            var (role, _) = granting[0];
            return AccessDecision.Deny(
                $"Право «{required.ToShortCode()}» на «{resource.FileName}» дає роль «{role.Name}», але вона активна лише " +
                $"{role.TimeText}; зараз {TimeRestriction.MomentText(moment)} — поза дозволеним часом.");
        }

        string inherited = string.Equals(active.Permission.Source, active.Role.Name, StringComparison.OrdinalIgnoreCase)
            ? "" : $" (успадковано від ролі «{active.Permission.Source}»)";
        return AccessDecision.Allow(
            $"Роль «{active.Role.Name}»{inherited}: право «{required.ToShortCode()}» ({operation.ToDisplayName()}); " +
            $"роль активна {active.Role.TimeText}, зараз {TimeRestriction.MomentText(moment)}.");
    }

    /// <summary>
    /// Підсумкові права користувача на ресурс у момент <paramref name="moment"/>:
    ///   • Full        — дозволено всі операції типу (перегляд і редагування / виконання);
    ///   • ReadOnly    — дозволено лише перегляд;
    ///   • OutsideTime — привілеї є, але жодна роль з ними зараз не активна;
    ///   • None        — жодна роль не має привілеїв на ресурс.
    /// </summary>
    public static RightsDecision DecideRights(User user, Resource resource, IReadOnlyList<Role> userRoles,
                                              Func<string, Role?> findRole, DateTime moment)
    {
        var applicable = resource.Kind.ApplicableRights();
        var perRole = userRoles
            .Select(role => (Role: role, Rights: EffectivePermissions(role, findRole)
                .Where(p => string.Equals(p.FileName, resource.FileName, StringComparison.OrdinalIgnoreCase))
                .Aggregate(DiscretionaryRight.None, (acc, p) => acc | p.Rights) & applicable))
            .Where(x => x.Rights != DiscretionaryRight.None)
            .ToList();

        var operations = resource.Kind.FullAccessOperations();
        if (perRole.Count == 0)
            return new RightsDecision(AccessRights.None, resource.Kind,
                Decide(user, resource, operations[0], userRoles, findRole, moment).Reason, "немає прав");

        var activeRoles = perRole.Where(x => x.Role.IsActiveAt(moment)).ToList();
        var nowRights = activeRoles.Aggregate(DiscretionaryRight.None, (acc, x) => acc | x.Rights);
        var allRights = perRole.Aggregate(DiscretionaryRight.None, (acc, x) => acc | x.Rights);

        var decisions = operations.Select(op => Decide(user, resource, op, userRoles, findRole, moment)).ToList();
        if (decisions.All(d => d.Allowed))
            return new RightsDecision(AccessRights.Full, resource.Kind, decisions[0].Reason,
                $"{nowRights.ToShortCode()} ({RightsWords(resource.Kind, nowRights)})\nроль: {RoleNames(activeRoles.Select(x => x.Role))}");

        if (activeRoles.Count == 0)
            return new RightsDecision(AccessRights.OutsideTime, resource.Kind,
                $"Привілеї «{allRights.ToShortCode()}» дають ролі {string.Join(", ", perRole.Select(x => $"«{x.Role.Name}» ({x.Role.TimeText})"))}; " +
                $"зараз {TimeRestriction.MomentText(moment)} жодна з них не активна — доступ заборонено.",
                $"{allRights.ToShortCode()} — зараз заборонено\nроль: {RoleNames(perRole.Select(x => x.Role))}");

        var read = Decide(user, resource, AccessOperation.Read, userRoles, findRole, moment);
        if (read.Allowed)
            return new RightsDecision(AccessRights.ReadOnly, resource.Kind, read.Reason,
                $"{nowRights.ToShortCode()} ({RightsWords(resource.Kind, nowRights)})\nроль: {RoleNames(activeRoles.Select(x => x.Role))}");

        return new RightsDecision(AccessRights.None, resource.Kind, decisions.First(d => !d.Allowed).Reason, "немає прав");
    }

    private static string RoleNames(IEnumerable<Role> roles) => string.Join(", ", roles.Select(r => r.Name).Distinct());

    /// <summary>Слова для матриці: «перегляд», «перегляд, редагування», «виконання».</summary>
    private static string RightsWords(ResourceKind kind, DiscretionaryRight rights)
    {
        if (kind == ResourceKind.Executable)
            return "виконання";
        return (rights.HasFlag(DiscretionaryRight.Read), rights.HasFlag(DiscretionaryRight.Write)) switch
        {
            (true, true) => "перегляд, редагування",
            (true, false) => "перегляд",
            (false, true) => "лише запис",
            _ => "немає прав",
        };
    }
}
