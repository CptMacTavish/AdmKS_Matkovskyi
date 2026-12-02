// ============================================================================
// Файл: Services/AccessControl/AccessControlService.Discretionary.cs
// Призначення: КЕРУВАННЯ ДИСКРЕЦІЙНИМ РОЗМЕЖУВАННЯМ ДОСТУПУ (Лаб. №3, п. 3–4) —
// друга частина класу AccessControlService.
//
// Змішаний варіант дискреційної моделі (як у більшості ОС): правами на ресурс
// керує його ВЛАСНИК, а привілейований суб'єкт (адміністратор) може змінити
// права на будь-який ресурс і призначити власника.
//
//   • CanManageAcl()           — чи може користувач змінювати права на ресурс
//                                (власник ресурсу або адміністратор);
//   • SetAccessRights()        — надати / змінити права користувача на ресурс
//                                (комірка матриці) разом з обмеженням за часом;
//   • RevokeAccessRights()     — відкликати всі права користувача на ресурс;
//   • SetResourceOwner()       — призначити власника ресурсу (лише адміністратор);
//   • RegisterResourceDiscretionary() — додати новий ресурс: файл копіюється в Data,
//                                власником стає той, хто додав, прав ще ні в кого немає;
//   • GetCapabilities()        — права одного користувача на всі ресурси
//                                (рядок матриці доступу, «список повноважень»);
//   • ApplyDiscretionaryScheme() — застосувати спроєктовану матрицю (Schemes/DiscretionaryScheme.cs).
// Усі функції працюють ЛИШЕ при вибраній дискреційній технології, усі зміни
// записуються в журнал звернень.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Services;

public sealed partial class AccessControlService
{
    /// <summary>Чи може користувач змінювати права на ресурс: власник або адміністратор.</summary>
    public bool CanManageAcl(string actorUserName, Resource resource) =>
        IsAdmin(actorUserName) ||
        string.Equals(resource.Owner, actorUserName.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Ресурси, правами на які може керувати користувач.</summary>
    public IReadOnlyList<Resource> GetManageableResources(string actorUserName) =>
        GetResources().Where(r => CanManageAcl(actorUserName, r)).ToList();

    /// <summary>
    /// Надає або змінює права користувача на ресурс. <paramref name="time"/> — обмеження
    /// за часом (null — без обмеження). Якщо <paramref name="rights"/> = None, права відкликаються.
    /// Право w (редагування) надається лише разом з r (перегляд): щоб редагувати файл, його треба відкрити.
    /// </summary>
    public OperationResult SetAccessRights(string actorUserName, string fileName, string userName,
                                           DiscretionaryRight rights, TimeRestriction? time)
    {
        if (RequireTechnology(AccessControlTechnology.Discretionary, actorUserName, fileName, "надання прав") is { } wrong)
            return wrong;

        var resource = FindResource(fileName);
        if (resource is null)
            return OperationResult.Fail($"Ресурс «{fileName}» не зареєстровано.");

        var user = _users.Find(userName.Trim());
        if (user is null)
            return OperationResult.Fail($"Користувача «{userName}» не знайдено.");

        if (!CanManageAcl(actorUserName, resource))
            return DenyAclChange(actorUserName, resource.FileName,
                $"Змінювати права на «{resource.FileName}» може лише власник ресурсу ({resource.Owner ?? "не призначено"}) або адміністратор.");

        if (rights == DiscretionaryRight.None)
            return RevokeAccessRights(actorUserName, resource.FileName, user.UserName);

        var notApplicable = rights & ~resource.Kind.ApplicableRights();
        if (notApplicable != DiscretionaryRight.None)
            return OperationResult.Fail(
                $"Для типу «{resource.Kind.ToDisplayName()}» не можна надати право «{notApplicable.ToShortCode()}».");

        if (rights.HasFlag(DiscretionaryRight.Write) && !rights.HasFlag(DiscretionaryRight.Read))
            return OperationResult.Fail("Право w (редагування) надається лише разом із правом r (перегляд).");

        if (time is not null && time.Days.Distinct().Count() == 7)
            time.Days.Clear();   // усі дні = щодня
        if (time is not null && (time.From is null) != (time.To is null))
            return OperationResult.Fail("Для обмеження за годинами потрібно вказати і початок, і кінець проміжку.");
        if (time is { IsEffective: false })
            time = null;         // щодня й без годин = обмеження немає

        var entry = resource.FindAclEntry(user.UserName);
        string previous = entry is null ? "немає прав" : Describe(entry);
        if (entry is null)
        {
            entry = new AclEntry { UserName = user.UserName };
            resource.Acl.Add(entry);
        }
        entry.Rights = rights;
        entry.Time = time;
        entry.GrantedBy = actorUserName;
        entry.GrantedAt = Clock();
        _resources.Update(resource);

        AuditLog.Record(actorUserName, resource.FileName, "надання прав", true,
            $"{user.UserName}: {previous} → {Describe(entry)}", SourceUser);
        return OperationResult.Ok($"Користувачу «{user.UserName}» надано права на «{resource.FileName}»: {Describe(entry)}.");
    }

    /// <summary>Відкликає всі права користувача на ресурс (очищає комірку матриці).</summary>
    public OperationResult RevokeAccessRights(string actorUserName, string fileName, string userName)
    {
        if (RequireTechnology(AccessControlTechnology.Discretionary, actorUserName, fileName, "відкликання прав") is { } wrong)
            return wrong;

        var resource = FindResource(fileName);
        if (resource is null)
            return OperationResult.Fail($"Ресурс «{fileName}» не зареєстровано.");

        if (!CanManageAcl(actorUserName, resource))
            return DenyAclChange(actorUserName, resource.FileName,
                $"Відкликати права на «{resource.FileName}» може лише власник ресурсу або адміністратор.");

        var entry = resource.FindAclEntry(userName);
        if (entry is null)
            return OperationResult.Fail($"Користувач «{userName}» не має прав на «{resource.FileName}».");

        resource.Acl.Remove(entry);
        _resources.Update(resource);
        AuditLog.Record(actorUserName, resource.FileName, "відкликання прав", true,
            $"{entry.UserName}: {Describe(entry)} → немає прав", SourceUser);
        return OperationResult.Ok($"Права «{entry.UserName}» на «{resource.FileName}» відкликано.");
    }

    /// <summary>Призначає власника ресурсу. Виконує лише адміністратор (привілейований суб'єкт).</summary>
    public OperationResult SetResourceOwner(string actorUserName, string fileName, string ownerUserName)
    {
        if (RequireTechnology(AccessControlTechnology.Discretionary, actorUserName, fileName, "зміна власника") is { } wrong)
            return wrong;

        if (!IsAdmin(actorUserName))
            return DenyAclChange(actorUserName, fileName, "Призначати власника ресурсу може лише адміністратор.");

        var resource = FindResource(fileName);
        if (resource is null)
            return OperationResult.Fail($"Ресурс «{fileName}» не зареєстровано.");

        var owner = _users.Find(ownerUserName.Trim());
        if (owner is null)
            return OperationResult.Fail($"Користувача «{ownerUserName}» не знайдено.");

        string previous = resource.Owner ?? "не призначено";
        resource.Owner = owner.UserName;
        _resources.Update(resource);
        AuditLog.Record(actorUserName, resource.FileName, "зміна власника", true, $"{previous} → {owner.UserName}", SourceUser);
        return OperationResult.Ok($"Власником «{resource.FileName}» призначено «{owner.UserName}».");
    }

    /// <summary>
    /// Додає новий ресурс у дискреційній моделі: файл копіюється в Data, власником стає
    /// той, хто додав (адміністратор), прав ще ні в кого немає — їх потрібно надати явно.
    /// </summary>
    public OperationResult RegisterResourceDiscretionary(string actorUserName, string sourcePath)
    {
        string fileName = Path.GetFileName(sourcePath);
        if (RequireTechnology(AccessControlTechnology.Discretionary, actorUserName, fileName, "додавання ресурсу") is { } wrong)
            return wrong;

        if (!IsAdmin(actorUserName))
            return DenyAclChange(actorUserName, fileName, "Додавати ресурси може лише адміністратор.");

        if (!File.Exists(sourcePath))
            return OperationResult.Fail($"Файл «{sourcePath}» не знайдено.");

        if (ResourceKinds.FromFileName(fileName) is not { } kind)
            return OperationResult.Fail("Підтримуються лише текстові (.txt), графічні (.png, .jpg, .bmp, .gif) та виконувані (.exe) файли.");

        var existing = _resources.Find(fileName);
        if (existing is { Owner: not null })
            return OperationResult.Fail($"Ресурс «{fileName}» вже зареєстровано (власник — {existing.Owner}).");

        string destination = GetFullPath(fileName);
        bool alreadyInData = string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase);
        if (!alreadyInData)
        {
            if (File.Exists(destination))
                return OperationResult.Fail($"У каталозі Data вже є файл з ім'ям «{fileName}».");
            Directory.CreateDirectory(DataDirectory);
            File.Copy(sourcePath, destination);
        }

        var resource = existing ?? new Resource { FileName = fileName, Kind = kind, RegisteredAt = Clock() };
        resource.Owner = actorUserName;
        if (existing is null) _resources.Add(resource);
        else _resources.Update(resource);

        AuditLog.Record(actorUserName, fileName, "додавання ресурсу", true,
            $"Тип: {kind.ToDisplayName()}; власник: {actorUserName}; прав ще ні в кого немає", SourceUser);
        return OperationResult.Ok($"Ресурс «{fileName}» додано. Власник — {actorUserName}.\n" +
                                  "Прав на нього ще ні в кого немає: надайте їх користувачам.");
    }

    /// <summary>Права користувача на всі ресурси — рядок матриці доступу («список повноважень»).</summary>
    public IReadOnlyList<(Resource Resource, AclEntry Entry)> GetCapabilities(string userName) =>
        GetResources()
            .Select(r => (Resource: r, Entry: r.FindAclEntry(userName)))
            .Where(x => x.Entry is not null)
            .Select(x => (x.Resource, x.Entry!))
            .ToList();

    /// <summary>
    /// Застосовує спроєктовану матрицю (Schemes/DiscretionaryScheme.cs): власників і права на
    /// п'ять ресурсів Data. Права на ці ресурси замінюються повністю.
    /// </summary>
    public OperationResult ApplyDiscretionaryScheme(string actorUserName)
    {
        if (RequireTechnology(AccessControlTechnology.Discretionary, actorUserName, "дискреційна схема", "застосування схеми") is { } wrong)
            return wrong;
        if (!IsAdmin(actorUserName))
            return OperationResult.Fail("Застосувати схему може лише адміністратор.");

        SynchronizeWithDataDirectory();
        var missing = new List<string>();
        int owners = 0, entries = 0;

        foreach (var (fileName, owner) in DiscretionaryScheme.Owners)
        {
            if (FindResource(fileName) is not { } resource) { missing.Add(fileName); continue; }
            resource.Acl.Clear();
            _resources.Update(resource);
            if (SetResourceOwner(actorUserName, fileName, owner).Success) owners++;
            else missing.Add(owner);
        }

        foreach (var (fileName, userName, rights, time) in DiscretionaryScheme.Entries())
        {
            if (SetAccessRights(actorUserName, fileName, userName, rights, time).Success) entries++;
            else missing.Add($"{userName} → {fileName}");
        }

        string message = "Спроєктовану матрицю доступу застосовано.\n\n" +
                         $"Власників призначено: {owners}\n" +
                         $"Заповнено комірок матриці: {entries}";
        if (missing.Count > 0)
            message += $"\n\nНе вдалося: {string.Join(", ", missing.Distinct())}";
        return OperationResult.Ok(message);
    }

    /// <summary>Опис запису для журналу: «r, w (Пн–Пт 08:00–18:00)».</summary>
    private static string Describe(AclEntry entry) =>
        entry.Rights.ToShortCode() + (entry.Time is { } t ? $" ({t})" : " (без обмеження за часом)");

    /// <summary>Записує в журнал спробу змінити права без повноважень і повертає помилку.</summary>
    private OperationResult DenyAclChange(string actorUserName, string target, string reason)
    {
        AuditLog.Record(actorUserName, target, "зміна прав доступу", false, reason, SourceUser);
        return OperationResult.Fail(reason);
    }
}
