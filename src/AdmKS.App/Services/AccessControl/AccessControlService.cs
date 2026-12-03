// ============================================================================
// Файл: Services/AccessControl/AccessControlService.cs
// Призначення: МОНІТОР ЗВЕРНЕНЬ — «охоронець» між користувачами і файлами
// каталогу Data (Лаб. №2–3). Це СПІЛЬНЕ ЯДРО для всіх технологій.
//
// Клас розбито на три частини (partial):
//   • AccessControlService.cs               — ядро (цей файл):
//       – Technology / SetTechnology() — вибір технології (мандатне / дискреційне / рольове);
//       – RequireTechnology()          — функції однієї технології не працюють при іншій;
//       – Clock                        — джерело поточного часу (обмеження за часом, Лаб. №3);
//       – SynchronizeWithDataDirectory() — нові файли в Data реєструються БЕЗ прав
//                                        (доступ до них заборонено всім);
//       – CheckAccess / CheckFullAccess / CheckRights — лише рішення, без дії;
//       – DecideByTechnology()         — рішення за ВИБРАНОЮ технологією;
//       – Authorize()                  — перехоплення звернення: рішення + журнал;
//       – ReadText / WriteText / ReadImage / WriteImage / ReadBytes / WriteBytes /
//         Execute — захищені операції: спочатку Authorize, і лише потім робота з
//         файлом. При забороні — AccessDeniedException;
//   • AccessControlService.Mandatory.cs     — мандатне керування (рівні, мітки, модель);
//   • AccessControlService.Discretionary.cs — дискреційне керування (власники, списки прав);
//   • AccessControlService.RoleBased.cs     — [Лаб. №4] рольове керування (ролі, привілеї,
//                                             ієрархія ролей, призначення ролей користувачам).
// Вікна не працюють з файлами Data напряму — лише через ці функції,
// тому обійти правила через інтерфейс неможливо.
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
/// Монітор звернень — спільне ядро. Мандатне керування — у AccessControlService.Mandatory.cs,
/// дискреційне — у AccessControlService.Discretionary.cs, рольове — у AccessControlService.RoleBased.cs.
/// </summary>
public sealed partial class AccessControlService
{
    /// <summary>Джерело звернення для журналу: дія користувача у вікні.</summary>
    public const string SourceUser = "користувач";

    /// <summary>Джерело звернення для журналу: автоматична перевірка правил.</summary>
    public const string SourceVerification = "перевірка";

    private readonly IUserRepository _users;
    private readonly IResourceRepository _resources;
    private readonly IRoleRepository _roles;   // [Лаб. №4] ролі та призначення ролей

    public AccessControlService(IUserRepository users, IResourceRepository resources,
                                IRoleRepository roles, string dataDirectory, AccessAuditLog auditLog)
    {
        _users = users;
        _resources = resources;
        _roles = roles;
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

    /// <summary>
    /// [Лаб. №3–4] Нормалізує обмеження за часом (для прав матриці доступу і часу дії ролей):
    /// усі 7 днів = «щодня»; «щодня й без годин» = обмеження немає (null).
    /// Повертає текст помилки або null, якщо обмеження коректне.
    /// </summary>
    private static string? NormalizeTime(ref TimeRestriction? time)
    {
        if (time is null)
            return null;
        if (time.Days.Distinct().Count() == 7)
            time.Days.Clear();
        if ((time.From is null) != (time.To is null))
            return "Для обмеження за годинами потрібно вказати і початок, і кінець проміжку.";
        if (!time.IsEffective)
            time = null;
        return null;
    }

    public IReadOnlyList<User> GetUsers() => _users.GetAll();

    public IReadOnlyList<Resource> GetResources() => _resources.GetAll();

    public Resource? FindResource(string fileName) => _resources.Find(Path.GetFileName(fileName));

    /// <summary>Повний шлях до файлу ресурсу. Path.GetFileName відкидає «..\» — вийти за межі Data неможливо.</summary>
    public string GetFullPath(string fileName) => Path.Combine(DataDirectory, Path.GetFileName(fileName));

    public bool ResourceFileExists(Resource resource) => File.Exists(GetFullPath(resource.FileName));

    private bool IsAdmin(string userName) => _users.Find(userName.Trim())?.IsAdmin == true;

    // ========================================================================
    // 1. СИНХРОНІЗАЦІЯ З КАТАЛОГОМ Data (спільна для обох технологій)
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
    /// [Лаб. №3–4] <paramref name="moment"/> — момент часу для дискреційної та рольової моделей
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
            AccessControlTechnology.RoleBased => RoleBasedAccessPolicy.DecideRights(user, resource, GetUserRoles(user.UserName), FindRole, moment ?? Clock()),
            _ => new RightsDecision(AccessRights.None, kind, $"«{Technology.ToDisplayName()}» не реалізовано — доступ заборонено."),
        };
    }

    /// <summary>
    /// [Лаб. №3–4] Рішення за ВИБРАНОЮ технологією: мандатні правила (Лаб. №2)
    /// діють лише при мандатній технології, дискреційні — лише при дискреційній,
    /// рольові (Лаб. №4) — лише при рольовій.
    /// </summary>
    private AccessDecision DecideByTechnology(User user, Resource resource, AccessOperation operation, DateTime moment) =>
        Technology switch
        {
            AccessControlTechnology.Mandatory => MandatoryAccessPolicy.Decide(user, resource, operation, AccessModel),
            AccessControlTechnology.Discretionary => DiscretionaryAccessPolicy.Decide(user, resource, operation, moment),
            AccessControlTechnology.RoleBased => RoleBasedAccessPolicy.Decide(user, resource, operation, GetUserRoles(user.UserName), FindRole, moment),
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
