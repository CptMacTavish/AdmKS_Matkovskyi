// ============================================================================
// Файл: AppPaths.cs
// Призначення: ШЛЯХИ ДО ФАЙЛІВ, з якими працює програма.
//
//   • <папка з exe>\Database\users.json      — база користувачів (Лаб. №1);
//   • <папка з exe>\Database\resources.json  — мітки ресурсів (Лаб. №2);
//   • <папка з exe>\Database\access_log.txt  — журнал звернень (Лаб. №2);
//   • <папка з exe>\Database\roles.json      — ролі, їхні привілеї та призначення
//                                              ролей користувачам (Лаб. №4);
//   • каталог Data — ресурси, доступ до яких розмежовується (Лаб. №2).
//     Шукається поруч із програмою або в батьківських каталогах
//     (AdmKS_matkovskyi\App\…exe → AdmKS_matkovskyi\Data).
// ============================================================================

namespace AdmKS;

/// <summary>
/// Шляхи до файлів, з якими працює застосунок.
/// </summary>
public static class AppPaths
{
    private static string DatabaseDirectory => Path.Combine(AppContext.BaseDirectory, "Database");

    /// <summary>
    /// Файл бази даних користувачів (JSON). Зберігається в підкаталозі Database
    /// поруч із виконуваним файлом, тож база «їде» разом із застосунком.
    /// </summary>
    public static string UserDatabaseFile { get; } = Path.Combine(DatabaseDirectory, "users.json");

    /// <summary>[Лаб. №2] База ресурсів: мітки конфіденційності файлів і вид мандатної моделі.</summary>
    public static string ResourceDatabaseFile { get; } = Path.Combine(DatabaseDirectory, "resources.json");

    /// <summary>[Лаб. №2] Журнал усіх звернень користувачів до ресурсів.</summary>
    public static string AccessLogFile { get; } = Path.Combine(DatabaseDirectory, "access_log.txt");

    /// <summary>[Лаб. №4] База ролей: ролі, привілеї ролей, призначення ролей користувачам.</summary>
    public static string RoleDatabaseFile { get; } = Path.Combine(DatabaseDirectory, "roles.json");

    /// <summary>[Лаб. №2] Каталог Data з ресурсами (3 текстові документи, .exe, зображення).</summary>
    public static string DataDirectory { get; } = FindDataDirectory();

    /// <summary>
    /// Шукає каталог «Data», піднімаючись від папки програми вгору по дереву каталогів.
    /// Готова програма лежить у AdmKS_matkovskyi\App, а дані — в AdmKS_matkovskyi\Data,
    /// тому каталог знаходиться на першому ж кроці вгору. Якщо каталог не знайдено —
    /// використовується (і буде створений) каталог Data поруч із програмою.
    /// </summary>
    private static string FindDataDirectory()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "Data");
            if (Directory.Exists(candidate))
                return candidate;
        }
        return Path.Combine(AppContext.BaseDirectory, "Data");
    }
}
