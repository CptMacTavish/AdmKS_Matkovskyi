// ============================================================================
// Файл: Services/AccessControl/AccessControlService.Mandatory.cs
// Призначення: МАНДАТНА ЧАСТИНА МОНІТОРА ЗВЕРНЕНЬ (Лаб. №2) — керування
// рівнями доступу користувачів і мітками конфіденційності ресурсів.
// Друга частина (partial) класу AccessControlService.
//
// Функції виконує лише адміністратор і ЛИШЕ при мандатній технології
// (перевірка RequireTechnology на початку кожної функції):
//   • SetUserClearance()      — призначити / змінити рівень доступу користувача;
//   • SetResourceLabel()      — призначити / змінити мітку конфіденційності ресурсу;
//   • RegisterResource()      — додати НОВИЙ ресурс (файл копіюється в Data)
//                               з обов'язковим призначенням мітки;
//   • SetAccessModel()        — вибір моделі: ієрархічна / неієрархічна;
//   • ApplyDesignedScheme()   — застосувати спроєктовану схему (Schemes/MandatoryScheme.cs).
// Самі правила «так / ні» — у Security/Access/MandatoryAccessPolicy.cs.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Services;

public sealed partial class AccessControlService
{
    /// <summary>Призначає або змінює рівень доступу користувача. Виконує лише адміністратор.</summary>
    public OperationResult SetUserClearance(string actorUserName, string userName, SecurityLevel level)
    {
        if (RequireTechnology(AccessControlTechnology.Mandatory, actorUserName, userName, "зміна рівня доступу") is { } wrong)
            return wrong;
        if (!IsAdmin(actorUserName))
            return DenyLabelChange(actorUserName, userName, "Призначати рівні доступу може лише адміністратор.");

        var user = _users.Find(userName.Trim());
        if (user is null)
            return OperationResult.Fail($"Користувача «{userName}» не знайдено.");

        var previous = user.Clearance;
        user.Clearance = level;
        _users.Update(user);

        AuditLog.Record(actorUserName, user.UserName, "зміна рівня доступу", true,
            $"{previous.ToDisplayName()} → {level.ToDisplayName()}", SourceUser);
        return OperationResult.Ok($"Користувачу «{user.UserName}» призначено рівень доступу «{level.ToDisplayName()}».");
    }

    /// <summary>Призначає або змінює мітку конфіденційності ресурсу. Виконує лише адміністратор.</summary>
    public OperationResult SetResourceLabel(string actorUserName, string fileName, SecurityLevel label)
    {
        if (RequireTechnology(AccessControlTechnology.Mandatory, actorUserName, fileName, "зміна мітки") is { } wrong)
            return wrong;
        if (!IsAdmin(actorUserName))
            return DenyLabelChange(actorUserName, fileName, "Призначати мітки конфіденційності може лише адміністратор.");

        var resource = FindResource(fileName);
        if (resource is null)
            return OperationResult.Fail($"Ресурс «{fileName}» не зареєстровано.");

        var previous = resource.Label;
        resource.Label = label;
        resource.LabelAssignedBy = actorUserName;
        resource.LabelAssignedAt = DateTime.Now;
        _resources.Update(resource);

        AuditLog.Record(actorUserName, resource.FileName, "зміна мітки", true,
            $"{previous.ToDisplayName()} → {label.ToDisplayName()}", SourceUser);
        return OperationResult.Ok($"Ресурсу «{resource.FileName}» призначено мітку «{label.ToDisplayName()}».");
    }

    /// <summary>
    /// Додає новий ресурс. Файл копіюється в каталог Data (якщо він ще не там),
    /// і йому ОДРАЗУ призначається мітка конфіденційності — ресурс без мітки
    /// через цю функцію додати неможливо.
    /// </summary>
    public OperationResult RegisterResource(string actorUserName, string sourcePath, SecurityLevel label)
    {
        if (RequireTechnology(AccessControlTechnology.Mandatory, actorUserName, Path.GetFileName(sourcePath), "додавання ресурсу") is { } wrong)
            return wrong;
        if (!IsAdmin(actorUserName))
            return DenyLabelChange(actorUserName, Path.GetFileName(sourcePath), "Додавати ресурси може лише адміністратор.");

        if (!File.Exists(sourcePath))
            return OperationResult.Fail($"Файл «{sourcePath}» не знайдено.");

        string fileName = Path.GetFileName(sourcePath);
        if (ResourceKinds.FromFileName(fileName) is not { } kind)
            return OperationResult.Fail("Підтримуються лише текстові (.txt), графічні (.png, .jpg, .bmp, .gif) та виконувані (.exe) файли.");

        var existing = _resources.Find(fileName);
        if (existing is { HasLabel: true })
            return OperationResult.Fail($"Ресурс «{fileName}» вже зареєстровано з міткою «{existing.Label.ToDisplayName()}». Щоб змінити мітку, скористайтеся кнопкою «Змінити мітку».");

        string destination = GetFullPath(fileName);
        bool alreadyInData = string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase);
        if (!alreadyInData)
        {
            if (File.Exists(destination))
                return OperationResult.Fail($"У каталозі Data вже є файл з ім'ям «{fileName}».");

            Directory.CreateDirectory(DataDirectory);
            File.Copy(sourcePath, destination);
        }

        var resource = existing ?? new Resource { FileName = fileName, Kind = kind, RegisteredAt = DateTime.Now };
        resource.Label = label;
        resource.LabelAssignedBy = actorUserName;
        resource.LabelAssignedAt = DateTime.Now;

        if (existing is null)
            _resources.Add(resource);
        else
            _resources.Update(resource);

        AuditLog.Record(actorUserName, fileName, "додавання ресурсу", true,
            $"Тип: {kind.ToDisplayName()}; мітка: {label.ToDisplayName()}", SourceUser);
        return OperationResult.Ok($"Ресурс «{fileName}» ({kind.ToDisplayName().ToLowerInvariant()}) додано з міткою «{label.ToDisplayName()}».");
    }

    /// <summary>Змінює вид мандатної моделі. Виконує лише адміністратор.</summary>
    public OperationResult SetAccessModel(string actorUserName, AccessModelKind model)
    {
        if (RequireTechnology(AccessControlTechnology.Mandatory, actorUserName, "мандатна модель", "зміна моделі") is { } wrong)
            return wrong;
        if (!IsAdmin(actorUserName))
            return OperationResult.Fail("Змінювати модель розмежування доступу може лише адміністратор.");

        _resources.SetAccessModel(model);
        AuditLog.Record(actorUserName, "мандатна модель", "зміна моделі", true, model.ToDisplayName(), SourceUser);
        return OperationResult.Ok($"Встановлено модель: {model.ToDisplayName()}.");
    }

    /// <summary>
    /// Застосовує спроєктовану схему (MandatoryScheme.cs): призначає рівні доступу
    /// користувачам Matkovskyi_1 … _5, мітки п'яти ресурсам Data і ієрархічну модель.
    /// Усі зміни виконуються тими самими функціями, що й ручне призначення.
    /// </summary>
    public OperationResult ApplyDesignedScheme(string actorUserName)
    {
        if (RequireTechnology(AccessControlTechnology.Mandatory, actorUserName, "мандатна схема", "застосування схеми") is { } wrong)
            return wrong;
        if (!IsAdmin(actorUserName))
            return OperationResult.Fail("Застосувати схему може лише адміністратор.");

        SynchronizeWithDataDirectory();
        var missing = new List<string>();
        int usersDone = 0, resourcesDone = 0;

        foreach (var (userName, level) in MandatoryScheme.UserClearances)
        {
            if (SetUserClearance(actorUserName, userName, level).Success) usersDone++;
            else missing.Add(userName);
        }

        foreach (var (fileName, label) in MandatoryScheme.ResourceLabels)
        {
            if (SetResourceLabel(actorUserName, fileName, label).Success) resourcesDone++;
            else missing.Add(fileName);
        }

        SetAccessModel(actorUserName, MandatoryScheme.Model);

        string message = $"Спроєктовану схему застосовано.\n\n" +
                         $"Рівні доступу призначено користувачам: {usersDone}\n" +
                         $"Мітки призначено ресурсам: {resourcesDone}\n" +
                         $"Модель: {MandatoryScheme.Model.ToDisplayName()}";
        if (missing.Count > 0)
            message += $"\n\nНе знайдено: {string.Join(", ", missing)}";
        return OperationResult.Ok(message);
    }

    /// <summary>Записує в журнал спробу змінити мітку без прав і повертає помилку.</summary>
    private OperationResult DenyLabelChange(string actorUserName, string target, string reason)
    {
        AuditLog.Record(actorUserName, target, "зміна мітки", false, reason, SourceUser);
        return OperationResult.Fail(reason);
    }
}
