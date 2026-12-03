// ============================================================================
// Файл: Program.cs
// Призначення: ТОЧКА ВХОДУ — з цього файлу Windows починає виконання програми.
//
// Послідовність дій при запуску:
//   1. Відкриває базу даних користувачів (Database\users.json).
//   2. Якщо в базі ще немає користувачів Matkovskyi_1 … Matkovskyi_5 — створює їх.
//   3. Якщо в базі немає жодного адміністратора — призначає Matkovskyi_1.
//   4. [Лаб. №2] Відкриває базу ресурсів (Database\resources.json) і журнал
//      звернень, створює монітор звернень AccessControlService і реєструє
//      нові файли каталогу Data (без мітки — доступ до них заборонено,
//      доки адміністратор не призначить мітку).
//   5. [Лаб. №4] Відкриває базу ролей (Database\roles.json) для рольового розмежування.
//   6. Відкриває головне вікно (MainForm), яке одразу просить увійти.
// Якщо базу відкрити не вдалося — показує помилку і завершує роботу.
// ============================================================================

using AdmKS.Services;
using AdmKS.Storage;
using AdmKS.UI;

namespace AdmKS;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Налаштування WinForms (High DPI, візуальні стилі, шрифт) згенеровані SDK з .csproj.
        ApplicationConfiguration.Initialize();

        UserService userService;
        AccessControlService accessService;
        try
        {
            // Композиція залежностей: сховище -> сервіс -> UI.
            // Щоб змінити формат бази (наприклад, на SQLite), достатньо
            // реалізувати IUserRepository і підставити його тут.
            var repository = new JsonUserRepository(AppPaths.UserDatabaseFile);
            userService = new UserService(repository);

            // Створюємо 5 початкових користувачів, якщо їх ще немає в базі.
            userService.EnsureInitialUsers(AppInfo.InitialUserPrefix, AppInfo.InitialUserCount);

            // Пул адміністраторів не може бути порожнім: призначаємо початкового адміністратора.
            userService.EnsureInitialAdmin(AppInfo.InitialAdminUserName);

            // [Лаб. №2] Мандатне розмежування доступу: та сама база користувачів
            // (рівні доступу) + база ресурсів (мітки) + журнал звернень.
            // [Лаб. №3] У тій самій базі ресурсів зберігаються вибрана технологія
            // розмежування і матриця доступу (власники та списки доступу ресурсів).
            var resourceRepository = new JsonResourceRepository(AppPaths.ResourceDatabaseFile);
            var auditLog = new AccessAuditLog(AppPaths.AccessLogFile);
            // [Лаб. №4] Окрема база ролей: ролі, їхні привілеї та призначення ролей користувачам.
            var roleRepository = new JsonRoleRepository(AppPaths.RoleDatabaseFile);
            accessService = new AccessControlService(repository, resourceRepository, roleRepository, AppPaths.DataDirectory, auditLog);

            // Нові файли в Data реєструються без мітки — «непомічених» відкритих ресурсів немає.
            accessService.SynchronizeWithDataDirectory();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не вдалося відкрити базу даних:\n{AppPaths.UserDatabaseFile}\n{AppPaths.ResourceDatabaseFile}\n\n{ex.Message}",
                AppInfo.WindowTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Application.Run(new MainForm(userService, accessService));
    }
}
