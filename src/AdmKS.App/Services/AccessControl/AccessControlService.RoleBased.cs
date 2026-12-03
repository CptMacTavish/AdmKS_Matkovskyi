// ============================================================================
// Файл: Services/AccessControl/AccessControlService.RoleBased.cs
// Призначення: КЕРУВАННЯ РОЛЬОВИМ РОЗМЕЖУВАННЯМ ДОСТУПУ (Лаб. №4, п. 3–4) —
// четверта частина класу AccessControlService.
//
// Адміністрування в рольовій моделі централізоване: усі функції виконує лише
// адміністратор і ЛИШЕ при вибраній рольовій технології (RequireTechnology).
// Три групи адміністрування (як у теоретичних відомостях):
//   1) множина ролей і ієрархія ролей:
//        CreateRole() / UpdateRole() / DeleteRole() — створити, змінити (назва, опис,
//        успадковані ролі, обмеження за часом), видалити роль; цикли в ієрархії
//        заборонені;
//   2) привілеї ролей (PA):
//        SetRolePermission() — надати / змінити / відкликати права r / w / e ролі на ресурс;
//        RegisterResourceRoleBased() — додати новий ресурс (привілеї на нього
//        потім надаються ролям);
//   3) призначення ролей користувачам (UA):
//        AssignRole() / RevokeRole() — призначити / зняти роль (у т. ч. новим користувачам).
// Запити: GetRoles, GetUserRoles, GetActiveRoles (сеанс — ролі, активні зараз),
// GetRoleMembers, GetEffectivePermissions (з успадкованими).
// ApplyRoleBasedScheme() — застосувати спроєктовану схему (Schemes/RoleBasedScheme.cs).
// Усі зміни записуються в журнал звернень.
// ============================================================================

using AdmKS.Models;
using AdmKS.Security;

namespace AdmKS.Services;

public sealed partial class AccessControlService
{
    // ========================================================================
    // ЗАПИТИ
    // ========================================================================

    /// <summary>Шлях до бази ролей roles.json.</summary>
    public string RoleDatabaseLocation => _roles.Location;

    /// <summary>Усі ролі (множина R).</summary>
    public IReadOnlyList<Role> GetRoles() => _roles.GetRoles();

    public Role? FindRole(string roleName) => _roles.FindRole(roleName);

    /// <summary>Усі призначення ролей користувачам (множина UA).</summary>
    public IReadOnlyList<RoleAssignment> GetRoleAssignments() => _roles.GetAssignments();

    /// <summary>Ролі, призначені користувачу (у порядку списку ролей).</summary>
    public IReadOnlyList<Role> GetUserRoles(string userName)
    {
        var names = _roles.GetAssignments()
            .Where(a => string.Equals(a.UserName, userName.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(a => a.RoleName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return _roles.GetRoles().Where(r => names.Contains(r.Name)).ToList();
    }

    /// <summary>
    /// Сеанс користувача: призначені ролі, АКТИВНІ в момент <paramref name="moment"/>
    /// (null — зараз). Привілеї неактивних ролей у сеансі не діють.
    /// </summary>
    public IReadOnlyList<Role> GetActiveRoles(string userName, DateTime? moment = null)
    {
        var at = moment ?? Clock();
        return GetUserRoles(userName).Where(r => r.IsActiveAt(at)).ToList();
    }

    /// <summary>Користувачі, яким призначено роль.</summary>
    public IReadOnlyList<string> GetRoleMembers(string roleName) =>
        _roles.GetAssignments()
            .Where(a => string.Equals(a.RoleName, roleName, StringComparison.OrdinalIgnoreCase))
            .Select(a => a.UserName)
            .ToList();

    /// <summary>Привілеї ролі разом з успадкованими від молодших ролей.</summary>
    public IReadOnlyList<EffectivePermission> GetEffectivePermissions(string roleName) =>
        FindRole(roleName) is { } role
            ? RoleBasedAccessPolicy.EffectivePermissions(role, FindRole)
            : [];

    // ========================================================================
    // 1. РОЛІ ТА ІЄРАРХІЯ РОЛЕЙ
    // ========================================================================

    /// <summary>
    /// Створює нову роль. <paramref name="inherits"/> — ролі, привілеї яких вона успадковує;
    /// <paramref name="time"/> — коли роль активна (null — завжди).
    /// </summary>
    public OperationResult CreateRole(string actorUserName, string roleName, string description,
                                      IEnumerable<string> inherits, TimeRestriction? time)
    {
        roleName = roleName.Trim();
        if (RequireRoleAdmin(actorUserName, roleName, "створення ролі") is { } denied)
            return denied;

        if (roleName.Length == 0)
            return OperationResult.Fail("Назва ролі не може бути порожньою.");
        if (FindRole(roleName) is not null)
            return OperationResult.Fail($"Роль «{roleName}» вже існує.");

        var juniors = inherits.Select(n => n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (ValidateInherits(roleName, juniors) is { } inheritError)
            return OperationResult.Fail(inheritError);
        if (NormalizeTime(ref time) is { } timeError)
            return OperationResult.Fail(timeError);

        var role = new Role
        {
            Name = roleName,
            Description = description.Trim(),
            Inherits = juniors.Select(n => FindRole(n)!.Name).ToList(),
            Time = time,
            CreatedBy = actorUserName,
            CreatedAt = Clock(),
        };
        _roles.AddRole(role);

        AuditLog.Record(actorUserName, role.Name, "створення ролі", true, DescribeRole(role), SourceUser);
        return OperationResult.Ok($"Роль «{role.Name}» створено. Тепер надайте їй привілеї на ресурси.");
    }

    /// <summary>
    /// Змінює роль: назву, опис, успадковані ролі та час дії. При перейменуванні
    /// оновлюються призначення користувачам і посилання в інших ролях.
    /// </summary>
    public OperationResult UpdateRole(string actorUserName, string roleName, string newName, string description,
                                      IEnumerable<string> inherits, TimeRestriction? time)
    {
        if (RequireRoleAdmin(actorUserName, roleName, "зміна ролі") is { } denied)
            return denied;

        var role = FindRole(roleName);
        if (role is null)
            return OperationResult.Fail($"Роль «{roleName}» не знайдено.");

        newName = newName.Trim();
        if (newName.Length == 0)
            return OperationResult.Fail("Назва ролі не може бути порожньою.");
        if (!string.Equals(newName, role.Name, StringComparison.OrdinalIgnoreCase) && FindRole(newName) is not null)
            return OperationResult.Fail($"Роль «{newName}» вже існує.");

        var juniors = inherits.Select(n => n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (juniors.Any(n => string.Equals(n, newName, StringComparison.OrdinalIgnoreCase)))
            return OperationResult.Fail("Роль не може успадковувати сама себе.");
        if (ValidateInherits(role.Name, juniors) is { } inheritError)
            return OperationResult.Fail(inheritError);
        if (NormalizeTime(ref time) is { } timeError)
            return OperationResult.Fail(timeError);

        string before = DescribeRole(role);
        string oldName = role.Name;

        role.Inherits = juniors.Select(n => FindRole(n)!.Name).ToList();
        role.Description = description.Trim();
        role.Time = time;

        if (!string.Equals(oldName, newName, StringComparison.Ordinal))
        {
            // Перейменування: оновлюємо призначення (UA) та ієрархію інших ролей.
            role.Name = newName;
            foreach (var assignment in _roles.GetAssignments().Where(a => string.Equals(a.RoleName, oldName, StringComparison.OrdinalIgnoreCase)))
                assignment.RoleName = newName;
            foreach (var other in _roles.GetRoles())
                for (int i = 0; i < other.Inherits.Count; i++)
                    if (string.Equals(other.Inherits[i], oldName, StringComparison.OrdinalIgnoreCase))
                        other.Inherits[i] = newName;
        }
        _roles.SaveChanges();

        AuditLog.Record(actorUserName, role.Name, "зміна ролі", true,
            (oldName != role.Name ? $"перейменовано «{oldName}» → «{role.Name}»; " : "") + $"{before} → {DescribeRole(role)}", SourceUser);
        return OperationResult.Ok($"Роль «{role.Name}» змінено.");
    }

    /// <summary>Видаляє роль разом з її призначеннями користувачам і посиланнями в ієрархії.</summary>
    public OperationResult DeleteRole(string actorUserName, string roleName)
    {
        if (RequireRoleAdmin(actorUserName, roleName, "видалення ролі") is { } denied)
            return denied;

        var role = FindRole(roleName);
        if (role is null)
            return OperationResult.Fail($"Роль «{roleName}» не знайдено.");

        var members = GetRoleMembers(role.Name);
        foreach (var assignment in _roles.GetAssignments().Where(a => string.Equals(a.RoleName, role.Name, StringComparison.OrdinalIgnoreCase)).ToList())
            _roles.RemoveAssignment(assignment);
        foreach (var other in _roles.GetRoles())
            other.Inherits.RemoveAll(n => string.Equals(n, role.Name, StringComparison.OrdinalIgnoreCase));
        _roles.RemoveRole(role);

        AuditLog.Record(actorUserName, role.Name, "видалення ролі", true,
            members.Count == 0 ? "роль нікому не була призначена" : $"знято з користувачів: {string.Join(", ", members)}", SourceUser);
        return OperationResult.Ok($"Роль «{role.Name}» видалено." +
                                  (members.Count > 0 ? $"\nЇї знято з користувачів: {string.Join(", ", members)}." : ""));
    }

    // ========================================================================
    // 2. ПРИВІЛЕЇ РОЛЕЙ (PA)
    // ========================================================================

    /// <summary>
    /// Надає / змінює права ролі на ресурс. <paramref name="rights"/> = None — привілей відкликається.
    /// Для .exe — лише e; для інших файлів — r, w (w лише разом з r).
    /// </summary>
    public OperationResult SetRolePermission(string actorUserName, string roleName, string fileName, DiscretionaryRight rights)
    {
        if (RequireRoleAdmin(actorUserName, roleName, "зміна привілею ролі") is { } denied)
            return denied;

        var role = FindRole(roleName);
        if (role is null)
            return OperationResult.Fail($"Роль «{roleName}» не знайдено.");
        var resource = FindResource(fileName);
        if (resource is null)
            return OperationResult.Fail($"Ресурс «{fileName}» не зареєстровано.");

        var notApplicable = rights & ~resource.Kind.ApplicableRights();
        if (notApplicable != DiscretionaryRight.None)
            return OperationResult.Fail(
                $"Для типу «{resource.Kind.ToDisplayName()}» не можна надати право «{notApplicable.ToShortCode()}».");
        if (rights.HasFlag(DiscretionaryRight.Write) && !rights.HasFlag(DiscretionaryRight.Read))
            return OperationResult.Fail("Право w (редагування) надається лише разом із правом r (перегляд).");

        var permission = role.FindPermission(resource.FileName);
        string before = permission?.Rights.ToShortCode() ?? "–";
        if (rights == DiscretionaryRight.None)
        {
            if (permission is null)
                return OperationResult.Fail($"Роль «{role.Name}» не має власного привілею на «{resource.FileName}».");
            role.Permissions.Remove(permission);
        }
        else if (permission is null)
        {
            role.Permissions.Add(new RolePermission { FileName = resource.FileName, Rights = rights });
        }
        else
        {
            permission.Rights = rights;
        }
        _roles.UpdateRole(role);

        AuditLog.Record(actorUserName, role.Name, "зміна привілею ролі", true,
            $"{resource.FileName}: {before} → {rights.ToShortCode()}", SourceUser);
        return OperationResult.Ok(rights == DiscretionaryRight.None
            ? $"Привілей ролі «{role.Name}» на «{resource.FileName}» відкликано."
            : $"Ролі «{role.Name}» надано привілей на «{resource.FileName}»: {rights.ToShortCode()} ({rights.ToDisplayName()}).");
    }

    /// <summary>
    /// Додає новий ресурс у рольовій моделі: файл копіюється в Data і реєструється;
    /// привілеїв на нього ще не має жодна роль — їх потрібно надати ролям явно.
    /// </summary>
    public OperationResult RegisterResourceRoleBased(string actorUserName, string sourcePath)
    {
        string fileName = Path.GetFileName(sourcePath);
        if (RequireRoleAdmin(actorUserName, fileName, "додавання ресурсу") is { } denied)
            return denied;

        if (!File.Exists(sourcePath))
            return OperationResult.Fail($"Файл «{sourcePath}» не знайдено.");
        if (ResourceKinds.FromFileName(fileName) is not { } kind)
            return OperationResult.Fail("Підтримуються лише текстові (.txt), графічні (.png, .jpg, .bmp, .gif) та виконувані (.exe) файли.");

        string destination = GetFullPath(fileName);
        bool alreadyInData = string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase);
        if (!alreadyInData)
        {
            if (File.Exists(destination))
                return OperationResult.Fail($"У каталозі Data вже є файл з ім'ям «{fileName}».");
            Directory.CreateDirectory(DataDirectory);
            File.Copy(sourcePath, destination);
        }

        if (_resources.Find(fileName) is null)
            _resources.Add(new Resource { FileName = fileName, Kind = kind, RegisteredAt = Clock() });

        AuditLog.Record(actorUserName, fileName, "додавання ресурсу", true,
            $"Тип: {kind.ToDisplayName()}; привілеїв ще не має жодна роль", SourceUser);
        return OperationResult.Ok($"Ресурс «{fileName}» додано.\nПривілеїв на нього ще не має жодна роль: надайте їх ролям.");
    }

    // ========================================================================
    // 3. ПРИЗНАЧЕННЯ РОЛЕЙ КОРИСТУВАЧАМ (UA)
    // ========================================================================

    /// <summary>Призначає роль користувачу (у тому числі новому).</summary>
    public OperationResult AssignRole(string actorUserName, string userName, string roleName)
    {
        if (RequireRoleAdmin(actorUserName, userName, "призначення ролі") is { } denied)
            return denied;

        var user = _users.Find(userName.Trim());
        if (user is null)
            return OperationResult.Fail($"Користувача «{userName}» не знайдено.");
        var role = FindRole(roleName);
        if (role is null)
            return OperationResult.Fail($"Роль «{roleName}» не знайдено.");
        if (GetUserRoles(user.UserName).Contains(role))
            return OperationResult.Fail($"Користувачу «{user.UserName}» вже призначено роль «{role.Name}».");

        _roles.AddAssignment(new RoleAssignment
        {
            UserName = user.UserName,
            RoleName = role.Name,
            AssignedBy = actorUserName,
            AssignedAt = Clock(),
        });
        AuditLog.Record(actorUserName, user.UserName, "призначення ролі", true, $"+ {role.Name} ({role.TimeText})", SourceUser);
        return OperationResult.Ok($"Користувачу «{user.UserName}» призначено роль «{role.Name}».");
    }

    /// <summary>Знімає роль з користувача.</summary>
    public OperationResult RevokeRole(string actorUserName, string userName, string roleName)
    {
        if (RequireRoleAdmin(actorUserName, userName, "зняття ролі") is { } denied)
            return denied;

        var assignment = _roles.GetAssignments().FirstOrDefault(a =>
            string.Equals(a.UserName, userName.Trim(), StringComparison.OrdinalIgnoreCase) &&
            string.Equals(a.RoleName, roleName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (assignment is null)
            return OperationResult.Fail($"Користувачу «{userName}» не призначено роль «{roleName}».");

        _roles.RemoveAssignment(assignment);
        AuditLog.Record(actorUserName, assignment.UserName, "зняття ролі", true, $"− {assignment.RoleName}", SourceUser);
        return OperationResult.Ok($"Роль «{assignment.RoleName}» знято з користувача «{assignment.UserName}».");
    }

    // ========================================================================
    // СПРОЄКТОВАНА СХЕМА
    // ========================================================================

    /// <summary>
    /// Застосовує спроєктовану схему (Schemes/RoleBasedScheme.cs) тими самими функціями,
    /// що й ручне налаштування: створює / оновлює три ролі, надає їм привілеї
    /// та призначає ролі користувачам (попередні ролі цих користувачів знімаються).
    /// </summary>
    public OperationResult ApplyRoleBasedScheme(string actorUserName)
    {
        if (RequireRoleAdmin(actorUserName, "рольова схема", "застосування схеми") is { } denied)
            return denied;

        SynchronizeWithDataDirectory();
        var failed = new List<string>();
        int permissions = 0, assignments = 0;

        foreach (var definition in RoleBasedScheme.Roles())
        {
            var result = FindRole(definition.Name) is null
                ? CreateRole(actorUserName, definition.Name, definition.Description, definition.Inherits, definition.Time)
                : UpdateRole(actorUserName, definition.Name, definition.Name, definition.Description, definition.Inherits, definition.Time);
            if (!result.Success) { failed.Add(definition.Name); continue; }

            // Привілеї ролі замінюються спроєктованими.
            var role = FindRole(definition.Name)!;
            foreach (var old in role.Permissions.ToList())
                SetRolePermission(actorUserName, role.Name, old.FileName, DiscretionaryRight.None);
            foreach (var (fileName, rights) in definition.Permissions)
            {
                if (SetRolePermission(actorUserName, role.Name, fileName, rights).Success) permissions++;
                else failed.Add($"{role.Name} → {fileName}");
            }
        }

        foreach (string userName in RoleBasedScheme.Assignments().Select(a => a.UserName).Distinct())
            foreach (var role in GetUserRoles(userName).ToList())
                RevokeRole(actorUserName, userName, role.Name);
        foreach (var (userName, roleName) in RoleBasedScheme.Assignments())
        {
            if (AssignRole(actorUserName, userName, roleName).Success) assignments++;
            else failed.Add($"{userName} → {roleName}");
        }

        string message = "Спроєктовану схему ролей застосовано.\n\n" +
                         $"Ролей: {RoleBasedScheme.Roles().Count}\n" +
                         $"Привілеїв надано ролям: {permissions}\n" +
                         $"Ролей призначено користувачам: {assignments}";
        if (failed.Count > 0)
            message += $"\n\nНе вдалося: {string.Join(", ", failed.Distinct())}";
        return OperationResult.Ok(message);
    }

    // ========================================================================
    // ДОПОМІЖНІ
    // ========================================================================

    /// <summary>
    /// Перевірка повноважень: функція належить до рольової технології і виконується
    /// лише адміністратором. null — усе гаразд.
    /// </summary>
    private OperationResult? RequireRoleAdmin(string actorUserName, string target, string operation)
    {
        if (RequireTechnology(AccessControlTechnology.RoleBased, actorUserName, target, operation) is { } wrong)
            return wrong;
        if (IsAdmin(actorUserName))
            return null;

        const string reason = "Керувати ролями, привілеями ролей і призначенням ролей може лише адміністратор.";
        AuditLog.Record(actorUserName, target, operation, false, reason, SourceUser);
        return OperationResult.Fail(reason);
    }

    /// <summary>Успадковані ролі мають існувати, а ієрархія — не містити циклів. null — усе гаразд.</summary>
    private string? ValidateInherits(string roleName, IReadOnlyList<string> juniors)
    {
        var missing = juniors.Where(n => FindRole(n) is null).ToList();
        if (missing.Count > 0)
            return $"Ролей не знайдено: {string.Join(", ", missing)}.";
        if (juniors.Any(n => string.Equals(n, roleName, StringComparison.OrdinalIgnoreCase)))
            return "Роль не може успадковувати сама себе.";
        if (RoleBasedAccessPolicy.CreatesCycle(roleName, juniors, FindRole))
            return $"Ієрархія ролей не може містити циклів: одна з вибраних ролей уже успадковує «{roleName}».";
        return null;
    }

    /// <summary>Опис ролі для журналу: «Пн–Пт 08:00–18:00; успадковує: Оператор».</summary>
    private static string DescribeRole(Role role) =>
        role.TimeText + (role.Inherits.Count > 0 ? $"; успадковує: {string.Join(", ", role.Inherits)}" : "");
}
