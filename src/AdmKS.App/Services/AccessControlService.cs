// ============================================================================
// Файл: Services/AccessControlService.cs
// Призначення: МАНДАТНЕ РОЗМЕЖУВАННЯ ДОСТУПУ ДО РЕСУРСІВ (Лаб. №2) —
// «монітор звернень» і керування мітками.
//
// 1) Керування мітками (виконує лише адміністратор):
//   • SetUserClearance()      — призначити / змінити рівень доступу користувача;
//   • SetResourceLabel()      — призначити / змінити мітку конфіденційності ресурсу;
//   • RegisterResource()      — додати НОВИЙ ресурс (файл копіюється в Data)
//                               з обов'язковим призначенням мітки;
//   • SetAccessModel()        — вибір моделі: ієрархічна / неієрархічна;
//   • ApplyDesignedScheme()   — застосувати спроєктовану схему (MandatoryScheme.cs);
//   • SynchronizeWithDataDirectory() — знайти нові файли в Data і зареєструвати
//                               їх БЕЗ мітки (доступ до них заборонено, доки
//                               адміністратор не призначить мітку).
// 2) Монітор звернень (перехоплює КОЖНЕ звернення до файлу):
//   • CheckAccess() / CheckFullAccess() — лише рішення, без виконання дії;
//   • ReadText / WriteText / ReadImage / WriteImage / ReadBytes / WriteBytes /
//     Execute — захищені операції: спочатку перевірка правил і запис у журнал,
//     і лише потім робота з файлом. При забороні — AccessDeniedException.
// Вікна не працюють з файлами Data напряму — лише через ці функції,
// тому обійти правила через інтерфейс неможливо.
//
// [Лаб. №3] Монітор звернень приймає рішення за ВИБРАНОЮ технологією:
//   • Technology / SetTechnology() — вибір технології (мандатне / дискреційне / рольове);
//   • функції керування мітками (розділ 1) працюють ЛИШЕ при мандатній технології;
//   • функції керування матрицею доступу — у файлі AccessControlService.Discretionary.cs —
//     працюють ЛИШЕ при дискреційній технології;
//   • Clock — джерело поточного часу для обмежень доступу за часом.
// ============================================================================

using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text;
using AdmKS.Models;
using AdmKS.Security;
using AdmKS.Storage;

namespace AdmKS.Services;

/// <summary>Виняток «доступ заборонено»: монітор звернень відхилив операцію.</summary>
public sealed class AccessDeniedException : Exception
{
    public AccessDeniedException(AccessDecision decision) : base(decision.Reason) => Decision = decision;

    public AccessDecision Decision { get; }
}

/// <summary>
/// Монітор звернень і керування мітками мандатної моделі
/// ([Лаб. №3] та матрицею доступу дискреційної моделі — у другій частині класу).
/// </summary>
public sealed partial class AccessControlService
{
    /// <summary>Джерело звернення для журналу: дія користувача у вікні.</summary>
    public const string SourceUser = "користувач";

    /// <summary>Джерело звернення для журналу: автоматична перевірка правил.</summary>
    public const string SourceVerification = "перевірка";

    private readonly IUserRepository _users;
    private readonly IResourceRepository _resources;

    public AccessControlService(IUserRepository users, IResourceRepository resources,
                                string dataDirectory, AccessAuditLog auditLog)
    {
        _users = users;
        _resources = resources;
        DataDirectory = dataDirectory;
        AuditLog = auditLog;
    }

    /// <summary>Каталог Data з ресурсами.</summary>
    public string DataDirectory { get; }

    /// <summary>Журнал звернень.</summary>
    public AccessAuditLog AuditLog { get; }

    /// <summary>Шлях до бази ресурсів resources.json.</summary>
    public string ResourceDatabaseLocation => _resources.Location;

    /// <summary>Поточна мандатна модель (ієрархічна / неієрархічна).</summary>
    public AccessModelKind AccessModel => _resources.AccessModel;

    /// <summary>[Лаб. №3] Вибрана технологія розмежування доступу.</summary>
    public AccessControlTechnology Technology => _resources.Technology;

    /// <summary>
    /// [Лаб. №3] Джерело поточного часу для перевірки обмежень за часом.
    /// За замовчуванням — системний годинник комп'ютера.
    /// </summary>
    public Func<DateTime> Clock { get; set; } = () => DateTime.Now;

    /// <summary>
    /// [Лаб. №3] Вибір технології розмежування доступу. Виконує лише адміністратор.
    /// Рольова технологія ще не реалізована, тому вибрати її не можна.
    /// </summary>
    public OperationResult SetTechnology(string actorUserName, AccessControlTechnology technology)
    {
        if (!IsAdmin(actorUserName))
        {
            AuditLog.Record(actorUserName, "налаштування", "зміна технології", false,
                "Змінювати технологію розмежування доступу може лише адміністратор.", SourceUser);
            return OperationResult.Fail("Змінювати технологію розмежування доступу може лише адміністратор.");
        }

        if (!technology.IsImplemented())
            return OperationResult.Fail($"«{technology.ToDisplayName()}» ще не реалізовано в цій версії додатку.");

        var previous = Technology;
        _resources.SetTechnology(technology);
        AuditLog.Record(actorUserName, "налаштування", "зміна технології", true,
            $"{previous.ToDisplayName()} → {technology.ToDisplayName()}", SourceUser);
        return OperationResult.Ok($"Встановлено технологію: {technology.ToDisplayName()}.");
    }

    /// <summary>
    /// [Лаб. №3] Перевіряє, що вибрано потрібну технологію: функції однієї технології
    /// не виконуються, коли в налаштуваннях вибрано іншу. null — усе гаразд.
    /// </summary>
    private OperationResult? RequireTechnology(AccessControlTechnology required, string actorUserName, string target, string operation)
    {
        if (Technology == required)
            return null;

        string reason = $"Функція недоступна: у налаштуваннях вибрано «{Technology.ToDisplayName()}», " +
                        $"а вона належить до технології «{required.ToDisplayName()}».";
        AuditLog.Record(actorUserName, target, operation, false, reason, SourceUser);
        return OperationResult.Fail(reason);
    }

    public IReadOnlyList<User> GetUsers() => _users.GetAll();

    public IReadOnlyList<Resource> GetResources() => _resources.GetAll();

    public Resource? FindResource(string fileName) => _resources.Find(Path.GetFileName(fileName));

    /// <summary>Повний шлях до файлу ресурсу. Path.GetFileName відкидає «..\» — вийти за межі Data неможливо.</summary>
    public string GetFullPath(string fileName) => Path.Combine(DataDirectory, Path.GetFileName(fileName));

    public bool ResourceFileExists(Resource resource) => File.Exists(GetFullPath(resource.FileName));

    private bool IsAdmin(string userName) => _users.Find(userName.Trim())?.IsAdmin == true;

    // ========================================================================
    // 1. КЕРУВАННЯ МІТКАМИ
    // ========================================================================

    /// <summary>
    /// Реєструє файли каталогу Data, яких ще немає в базі ресурсів, БЕЗ мітки.
    /// Так у системі не з'являється «непомічених» ресурсів, до яких хтось має доступ:
    /// новий файл недоступний нікому, доки адміністратор не призначить мітку.
    /// Повертає список щойно зареєстрованих ресурсів.
    /// </summary>
    public IReadOnlyList<Resource> SynchronizeWithDataDirectory()
    {
        var added = new List<Resource>();
        if (!Directory.Exists(DataDirectory))
            return added;

        foreach (string path in Directory.EnumerateFiles(DataDirectory).Order(StringComparer.OrdinalIgnoreCase))
        {
            string fileName = Path.GetFileName(path);
            if (ResourceKinds.FromFileName(fileName) is not { } kind || _resources.Find(fileName) is not null)
                continue;

            var resource = new Resource { FileName = fileName, Kind = kind, Label = null, RegisteredAt = DateTime.Now };
            _resources.Add(resource);
            added.Add(resource);

            AuditLog.Record("система", fileName, "реєстрація ресурсу", true,
                "Знайдено новий файл у каталозі Data; мітку конфіденційності ще не призначено — доступ заборонено.",
                "синхронізація");
        }
        return added;
    }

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

    // ========================================================================
    // 2. МОНІТОР ЗВЕРНЕНЬ
    // ========================================================================

    /// <summary>
    /// Рішення щодо операції без її виконання і без запису в журнал
    /// (для показу прав у таблицях).
    /// </summary>
    public AccessDecision CheckAccess(string userName, string fileName, AccessOperation operation)
    {
        var (_, _, decision) = Decide(userName, fileName, operation);
        return decision;
    }

    /// <summary>Чи має користувач повний доступ до ресурсу (усі операції його типу).</summary>
    public AccessDecision CheckFullAccess(string userName, string fileName)
    {
        var user = _users.Find(userName.Trim());
        var resource = FindResource(fileName);
        if (user is null)
            return AccessDecision.Deny($"Користувача «{userName}» не знайдено.");
        if (resource is null)
            return AccessDecision.Deny($"Ресурс «{Path.GetFileName(fileName)}» не зареєстровано.");

        var rights = CheckRights(userName, fileName);
        return new AccessDecision(rights.Full, rights.Reason);
    }

    /// <summary>
    /// Обсяг прав користувача на ресурс: «повний доступ», «лише читання» або «заборонено»
    /// (для матриці доступу і таблиці ресурсів; без запису в журнал).
    /// [Лаб. №3] <paramref name="moment"/> — момент часу для дискреційної моделі
    /// (null — зараз): дає змогу подивитися матрицю «на інший час».
    /// </summary>
    public RightsDecision CheckRights(string userName, string fileName, DateTime? moment = null)
    {
        var user = _users.Find(userName.Trim());
        var resource = FindResource(fileName);
        var kind = resource?.Kind ?? ResourceKinds.FromFileName(fileName) ?? ResourceKind.Text;
        if (user is null)
            return new RightsDecision(AccessRights.None, kind, $"Користувача «{userName}» не знайдено.");
        if (resource is null)
            return new RightsDecision(AccessRights.None, kind, $"Ресурс «{Path.GetFileName(fileName)}» не зареєстровано.");

        return Technology switch
        {
            AccessControlTechnology.Mandatory => MandatoryAccessPolicy.DecideRights(user, resource, AccessModel),
            AccessControlTechnology.Discretionary => DiscretionaryAccessPolicy.DecideRights(user, resource, moment ?? Clock()),
            _ => new RightsDecision(AccessRights.None, kind, $"«{Technology.ToDisplayName()}» не реалізовано — доступ заборонено."),
        };
    }

    /// <summary>
    /// [Лаб. №3] Рішення за ВИБРАНОЮ технологією: мандатні правила (Лаб. №2)
    /// діють лише при мандатній технології, дискреційні — лише при дискреційній.
    /// </summary>
    private AccessDecision DecideByTechnology(User user, Resource resource, AccessOperation operation, DateTime moment) =>
        Technology switch
        {
            AccessControlTechnology.Mandatory => MandatoryAccessPolicy.Decide(user, resource, operation, AccessModel),
            AccessControlTechnology.Discretionary => DiscretionaryAccessPolicy.Decide(user, resource, operation, moment),
            _ => AccessDecision.Deny($"«{Technology.ToDisplayName()}» не реалізовано — доступ заборонено."),
        };

    /// <summary>Знаходить актуальні записи користувача і ресурсу та приймає рішення за правилами.</summary>
    private (User? User, Resource? Resource, AccessDecision Decision) Decide(string userName, string fileName, AccessOperation operation)
    {
        // Записи беруться з бази щоразу заново: якщо адміністратор змінив мітку,
        // нове правило діє вже з наступного звернення.
        var user = _users.Find(userName.Trim());
        var resource = FindResource(fileName);

        if (user is null)
            return (null, resource, AccessDecision.Deny($"Користувача «{userName}» не знайдено."));
        if (resource is null)
            return (user, null, AccessDecision.Deny(
                $"Ресурс «{Path.GetFileName(fileName)}» не зареєстровано в базі ресурсів."));

        return (user, resource, DecideByTechnology(user, resource, operation, Clock()));
    }

    /// <summary>
    /// Перехоплення звернення: рішення + запис у журнал. Якщо доступ заборонено —
    /// AccessDeniedException, і операція з файлом не виконується.
    /// </summary>
    private Resource Authorize(string userName, string fileName, AccessOperation operation, string source)
    {
        var (_, resource, decision) = Decide(userName, fileName, operation);
        AuditLog.Record(userName, Path.GetFileName(fileName), operation, decision.Allowed, decision.Reason, source);

        if (!decision.Allowed)
            throw new AccessDeniedException(decision);

        return resource!;
    }

    // ========================================================================
    // 3. ЗАХИЩЕНІ ОПЕРАЦІЇ З ФАЙЛАМИ (виконуються лише після Authorize)
    // ========================================================================

    /// <summary>Перегляд текстового документа.</summary>
    public string ReadText(string userName, string fileName, string source = SourceUser)
    {
        var resource = Authorize(userName, fileName, AccessOperation.Read, source);
        return File.ReadAllText(GetFullPath(resource.FileName), Encoding.UTF8);
    }

    /// <summary>Збереження відредагованого текстового документа (UTF-8).</summary>
    public void WriteText(string userName, string fileName, string content, string source = SourceUser)
    {
        var resource = Authorize(userName, fileName, AccessOperation.Write, source);
        WriteAtomically(GetFullPath(resource.FileName),
            path => File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)));
    }

    /// <summary>
    /// Перегляд зображення. Повертається копія в пам'яті, тож файл не блокується
    /// і його можна буде перезаписати при збереженні.
    /// </summary>
    public Bitmap ReadImage(string userName, string fileName, string source = SourceUser)
    {
        var resource = Authorize(userName, fileName, AccessOperation.Read, source);
        using var stream = File.OpenRead(GetFullPath(resource.FileName));
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    /// <summary>Збереження відредагованого зображення у форматі за розширенням файлу.</summary>
    public void WriteImage(string userName, string fileName, Image image, string source = SourceUser)
    {
        var resource = Authorize(userName, fileName, AccessOperation.Write, source);
        var format = Path.GetExtension(resource.FileName).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => ImageFormat.Jpeg,
            ".bmp" => ImageFormat.Bmp,
            ".gif" => ImageFormat.Gif,
            _ => ImageFormat.Png,
        };
        WriteAtomically(GetFullPath(resource.FileName), path => image.Save(path, format));
    }

    /// <summary>Читання вмісту будь-якого ресурсу як байтів (для автоматичної перевірки правил).</summary>
    public byte[] ReadBytes(string userName, string fileName, string source = SourceUser)
    {
        var resource = Authorize(userName, fileName, AccessOperation.Read, source);
        return File.ReadAllBytes(GetFullPath(resource.FileName));
    }

    /// <summary>Запис байтів у ресурс (для автоматичної перевірки правил).</summary>
    public void WriteBytes(string userName, string fileName, byte[] content, string source = SourceUser)
    {
        var resource = Authorize(userName, fileName, AccessOperation.Write, source);
        WriteAtomically(GetFullPath(resource.FileName), path => File.WriteAllBytes(path, content));
    }

    /// <summary>
    /// Запуск виконуваного файлу. dryRun = true — лише перевірка права на виконання
    /// без фактичного запуску (використовується автоматичною перевіркою правил,
    /// щоб не відкривати десятки вікон програми).
    /// </summary>
    public void Execute(string userName, string fileName, bool dryRun = false, string source = SourceUser)
    {
        var resource = Authorize(userName, fileName, AccessOperation.Execute, source);
        string path = GetFullPath(resource.FileName);

        if (!File.Exists(path))
            throw new FileNotFoundException($"Файл «{resource.FileName}» не знайдено в каталозі Data.", path);

        if (dryRun)
            return;

        Process.Start(new ProcessStartInfo(path)
        {
            UseShellExecute = true,
            WorkingDirectory = DataDirectory,
        });
    }

    /// <summary>
    /// Запис через тимчасовий файл (.tmp не є підтримуваним типом ресурсу,
    /// тому синхронізація його не підхопить). Якщо збій — оригінал не пошкоджено.
    /// </summary>
    private static void WriteAtomically(string path, Action<string> write)
    {
        string tempPath = path + ".tmp";
        write(tempPath);
        File.Move(tempPath, path, overwrite: true);
    }
}
