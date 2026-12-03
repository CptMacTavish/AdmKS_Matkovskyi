// ============================================================================
// Файл: UI/MainForm.cs
// Призначення: ГОЛОВНЕ ВІКНО програми із заголовком «АКС_Матковський».
//
//   • при відкритті показує вікно входу; без входу програма закривається;
//   • меню: Файл, Користувачі, Ресурси, Дослідження, Адміністрування, Про автора;
//     пункт «Адміністрування» видно лише адміністраторам;
//   • [Лаб. №2] «Ресурси → Файли каталогу Data» — робота з файлами за правилами
//     мандатного доступу; «Адміністрування → Мандатне розмежування доступу» —
//     призначення міток; «Адміністрування → Матриця доступу та перевірка правил»;
//   • [Лаб. №3] «Адміністрування → Технологія розмежування доступу» — вибір
//     технології (мандатне / дискреційне / рольове); пункт «Мандатне розмежування»
//     доступний лише при мандатній технології, «Дискреційне розмежування» — лише
//     при дискреційній; «Ресурси → Права доступу до моїх ресурсів» — власник
//     ресурсу сам надає права на свої файли (дискреційна технологія);
//   • [Лаб. №4] «Адміністрування → Рольове розмежування доступу» — ролі, їхні
//     привілеї та призначення ролей (доступний лише при рольовій технології);
//   • у центрі та в рядку стану — ім'я користувача, який увійшов, тип облікового
//     запису, технологія розмежування, рівень доступу / ролі доступу (активні зараз),
//     тип паролю і час входу.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>
/// Головне вікно. Заголовок — «АКС_Матковський».
/// Після автентифікації відображає ім'я користувача, який увійшов.
/// </summary>
public sealed class MainForm : Form
{
    private readonly UserService _userService;
    private readonly AccessControlService _accessService;   // [Лаб. №2] монітор звернень
    private User? _currentUser;
    private DateTime _loginTime;

    private readonly Label _welcomeLabel = new()
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = new Font("Segoe UI", 16F),
    };
    private readonly ToolStripStatusLabel _statusLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };

    // Пункти меню, доступні лише автентифікованому користувачу.
    private readonly ToolStripMenuItem _usersMenu = new("&Користувачі");
    private readonly ToolStripMenuItem _resourcesMenu = new("&Ресурси");   // [Лаб. №2]
    private readonly ToolStripMenuItem _researchMenu = new("&Дослідження");
    private readonly ToolStripMenuItem _logoutItem = new("Ви&йти з облікового запису");

    // Вкладка меню лише для адміністраторів.
    private readonly ToolStripMenuItem _adminMenu = new("&Адміністрування");

    // [Лаб. №3] Пункти, доступні лише при відповідній технології розмежування доступу.
    private readonly ToolStripMenuItem _mandatoryItem = new("&Мандатне розмежування доступу…");
    private readonly ToolStripMenuItem _discretionaryItem = new("&Дискреційне розмежування доступу…");
    private readonly ToolStripMenuItem _ownerRightsItem = new("&Права доступу до моїх ресурсів…");
    private readonly ToolStripMenuItem _roleBasedItem = new("&Рольове розмежування доступу…");   // [Лаб. №4]

    public MainForm(UserService userService, AccessControlService accessService)
    {
        _userService = userService;
        _accessService = accessService;

        Text = AppInfo.WindowTitle;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(760, 460);
        MinimumSize = new Size(560, 360);

        var menu = BuildMenu();
        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(_statusLabel);

        // Порядок важливий для Dock: спочатку Fill, потім меню і рядок стану.
        Controls.Add(_welcomeLabel);
        Controls.Add(menu);
        Controls.Add(statusStrip);
        MainMenuStrip = menu;

        UpdateUiState();

        // Автентифікація при запуску: без входу застосунок закривається.
        Shown += (_, _) =>
        {
            if (!Login() && !IsDisposed)
                Close();
        };
    }

    private MenuStrip BuildMenu()
    {
        var fileMenu = new ToolStripMenuItem("&Файл");
        fileMenu.DropDownItems.Add(new ToolStripMenuItem("&Змінити користувача…", null, (_, _) => Login()));
        _logoutItem.Click += (_, _) => Logout();
        fileMenu.DropDownItems.Add(_logoutItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(new ToolStripMenuItem("В&ихід", null, (_, _) => Close()));

        _usersMenu.DropDownItems.Add(new ToolStripMenuItem("&База даних користувачів…", null, (_, _) => ShowUsers()));
        _usersMenu.DropDownItems.Add(new ToolStripMenuItem("З&мінити мій пароль…", null, (_, _) => ChangeOwnPassword()));

        // [Лаб. №2] Робота з файлами каталогу Data за правилами мандатного доступу.
        _resourcesMenu.DropDownItems.Add(new ToolStripMenuItem("&Файли каталогу Data…", null, (_, _) => ShowResources()));
        // [Лаб. №3] Власник ресурсу сам визначає права на свої файли (дискреційна модель).
        _ownerRightsItem.Click += (_, _) => ShowDiscretionaryAdmin(ownerMode: true);
        _resourcesMenu.DropDownItems.Add(_ownerRightsItem);

        _researchMenu.DropDownItems.Add(new ToolStripMenuItem("&Кількість комбінацій паролів…", null, (_, _) => ShowCombinations()));

        _adminMenu.DropDownItems.Add(new ToolStripMenuItem("&Панель адміністратора…", null, (_, _) => ShowAdminPanel()));
        // [Лаб. №3] Вибір технології розмежування доступу.
        _adminMenu.DropDownItems.Add(new ToolStripSeparator());
        _adminMenu.DropDownItems.Add(new ToolStripMenuItem("&Технологія розмежування доступу…", null, (_, _) => ShowTechnology()));
        // [Лаб. №2] / [Лаб. №3] Налаштування правил і перевірка — лише для адміністраторів.
        _mandatoryItem.Click += (_, _) => ShowMandatoryAdmin();
        _discretionaryItem.Click += (_, _) => ShowDiscretionaryAdmin(ownerMode: false);
        _roleBasedItem.Click += (_, _) => ShowRoleBasedAdmin();
        _adminMenu.DropDownItems.Add(_mandatoryItem);
        _adminMenu.DropDownItems.Add(_discretionaryItem);
        _adminMenu.DropDownItems.Add(_roleBasedItem);
        _adminMenu.DropDownItems.Add(new ToolStripMenuItem("Матриця доступу та &перевірка правил…", null, (_, _) => ShowAccessMatrix()));

        // «Про автора» — окремий пункт верхнього рівня меню.
        var aboutItem = new ToolStripMenuItem("&Про автора", null, (_, _) => ShowAbout());

        var menu = new MenuStrip();
        menu.Items.AddRange(new ToolStripItem[] { fileMenu, _usersMenu, _resourcesMenu, _researchMenu, _adminMenu, aboutItem });
        return menu;
    }

    /// <summary>
    /// Показує вікно входу. Повертає true, якщо вхід виконано.
    /// Якщо вичерпано спроби — застосунок закривається.
    /// </summary>
    private bool Login()
    {
        using var loginForm = new LoginForm(_userService);
        var dialogResult = loginForm.ShowDialog(this);

        if (loginForm.AttemptsExhausted)
        {
            Close();
            return false;
        }

        if (dialogResult != DialogResult.OK || loginForm.AuthenticatedUser is null)
            return _currentUser is not null; // скасування «Змінити користувача» залишає поточного

        _currentUser = loginForm.AuthenticatedUser;
        _loginTime = DateTime.Now;
        UpdateUiState();
        return true;
    }

    private void Logout()
    {
        _currentUser = null;
        UpdateUiState();

        if (!Login() && !IsDisposed)
            Close();
    }

    /// <summary>Оновлює текст вікна та доступність меню залежно від того, чи виконано вхід.</summary>
    private void UpdateUiState()
    {
        bool authenticated = _currentUser is not null;
        _usersMenu.Enabled = authenticated;
        _resourcesMenu.Enabled = authenticated;
        _researchMenu.Enabled = authenticated;
        _logoutItem.Enabled = authenticated;

        // «Адміністрування» показується лише адміністраторам.
        _adminMenu.Visible = _currentUser is not null && _userService.IsAdmin(_currentUser.UserName);

        // [Лаб. №3] Функції кожної технології доступні лише тоді, коли вибрано саме її.
        var technology = _accessService.Technology;
        _mandatoryItem.Enabled = technology == AccessControlTechnology.Mandatory;
        _discretionaryItem.Enabled = technology == AccessControlTechnology.Discretionary;
        _ownerRightsItem.Enabled = technology == AccessControlTechnology.Discretionary;
        _roleBasedItem.Enabled = technology == AccessControlTechnology.RoleBased;

        if (_currentUser is null)
        {
            _welcomeLabel.Text = "Користувач не автентифікований";
            _welcomeLabel.ForeColor = SystemColors.GrayText;
            _statusLabel.Text = "Вхід не виконано";
            return;
        }

        // Рівень доступу має сенс лише в мандатній моделі, ролі доступу — лише в рольовій.
        string accessInfo = technology switch
        {
            AccessControlTechnology.Mandatory => $"Рівень доступу: {_currentUser.Clearance.ToDisplayName()}",
            AccessControlTechnology.RoleBased => $"Рольове розмежування. {RolesInfo()}",
            _ => $"Технологія: {technology.ToShortName()} розмежування",
        };
        _welcomeLabel.Text = $"Вітаємо, {_currentUser.UserName}!\nВи успішно пройшли автентифікацію.\n" +
                             $"Роль: {_currentUser.RoleName}\n{accessInfo}";
        _welcomeLabel.ForeColor = SystemColors.ControlText;
        _statusLabel.Text =
            $"Користувач: {_currentUser.UserName}   |   Роль: {_currentUser.RoleName}   |   " +
            $"Розмежування: {technology.ToShortName()}   |   " +
            (technology == AccessControlTechnology.Mandatory ? $"Рівень доступу: {_currentUser.Clearance.ToDisplayName()}   |   " : "") +
            (technology == AccessControlTechnology.RoleBased ? $"{RolesInfo()}   |   " : "") +
            $"Тип паролю: {_currentUser.PasswordPolicy.ToDisplayName()}   |   Вхід: {_loginTime:g}";
    }

    /// <summary>[Лаб. №4] Ролі доступу користувача і ролі, активні зараз (сеанс).</summary>
    private string RolesInfo()
    {
        var roles = _accessService.GetUserRoles(_currentUser!.UserName);
        if (roles.Count == 0)
            return "Ролі доступу: не призначено";
        var active = _accessService.GetActiveRoles(_currentUser.UserName);
        return $"Ролі доступу: {string.Join(", ", roles.Select(r => r.Name))} " +
               $"(активні зараз: {(active.Count == 0 ? "немає" : string.Join(", ", active.Select(r => r.Name)))})";
    }

    private void ShowUsers()
    {
        if (_currentUser is null)
            return;

        using var form = new UsersForm(_userService, _accessService, _currentUser);
        form.ShowDialog(this);
        RefreshCurrentUser();
    }

    /// <summary>[Лаб. №2] Файли каталогу Data з правами поточного користувача.</summary>
    private void ShowResources()
    {
        if (_currentUser is null)
            return;

        using var form = new ResourcesForm(_accessService, _currentUser);
        form.ShowDialog(this);
    }

    /// <summary>[Лаб. №2] Призначення рівнів доступу і міток конфіденційності (лише адміністратор).</summary>
    private void ShowMandatoryAdmin()
    {
        if (!EnsureAdmin())
            return;
        if (_accessService.Technology != AccessControlTechnology.Mandatory)
        {
            Dialogs.Error(this, "Функція доступна лише при мандатному розмежуванні доступу.");
            UpdateUiState();
            return;
        }

        using var form = new MandatoryAdminForm(_accessService, _currentUser!);
        form.ShowDialog(this);
        RefreshCurrentUser();   // рівень доступу поточного користувача міг змінитися
    }

    /// <summary>[Лаб. №3] Вибір технології розмежування доступу (лише адміністратор).</summary>
    private void ShowTechnology()
    {
        if (!EnsureAdmin())
            return;

        using var form = new AccessTechnologyForm(_accessService, _currentUser!);
        form.ShowDialog(this);
        UpdateUiState();   // доступність пунктів меню залежить від технології
    }

    /// <summary>
    /// [Лаб. №3] Налаштування матриці доступу. Адміністратор бачить усі ресурси,
    /// власник (ownerMode) — лише свої.
    /// </summary>
    private void ShowDiscretionaryAdmin(bool ownerMode)
    {
        if (_currentUser is null)
            return;
        if (!ownerMode && !EnsureAdmin())
            return;
        if (_accessService.Technology != AccessControlTechnology.Discretionary)
        {
            Dialogs.Error(this, "Функція доступна лише при дискреційному розмежуванні доступу.");
            UpdateUiState();
            return;
        }
        if (ownerMode && _accessService.GetManageableResources(_currentUser.UserName).Count == 0)
        {
            Dialogs.Info(this, "Ви не є власником жодного ресурсу, тому не можете змінювати права доступу.");
            return;
        }

        using var form = new DiscretionaryAdminForm(_accessService, _currentUser);
        form.ShowDialog(this);
    }

    /// <summary>[Лаб. №4] Ролі, привілеї ролей і призначення ролей користувачам (лише адміністратор).</summary>
    private void ShowRoleBasedAdmin()
    {
        if (!EnsureAdmin())
            return;
        if (_accessService.Technology != AccessControlTechnology.RoleBased)
        {
            Dialogs.Error(this, "Функція доступна лише при рольовому розмежуванні доступу.");
            UpdateUiState();
            return;
        }

        using var form = new RoleBasedAdminForm(_accessService, _currentUser!);
        form.ShowDialog(this);
        UpdateUiState();   // ролі поточного користувача могли змінитися
    }

    /// <summary>[Лаб. №2] Матриця доступу, перевірка правил і журнал звернень (лише адміністратор).</summary>
    private void ShowAccessMatrix()
    {
        if (!EnsureAdmin())
            return;

        using var form = new AccessMatrixForm(_accessService);
        form.ShowDialog(this);
    }

    /// <summary>Повторна перевірка прав адміністратора перед відкриттям адміністративного вікна.</summary>
    private bool EnsureAdmin()
    {
        if (_currentUser is not null && _userService.IsAdmin(_currentUser.UserName))
            return true;

        Dialogs.Error(this, "Ця функція доступна лише адміністраторам.");
        RefreshCurrentUser();
        return false;
    }

    private void ChangeOwnPassword()
    {
        if (_currentUser is null)
            return;

        using var form = new PasswordForm(_userService, _currentUser, _currentUser, PasswordFormMode.Change);
        if (form.ShowDialog(this) == DialogResult.OK)
            RefreshCurrentUser();
    }

    private void ShowAdminPanel()
    {
        // Додаткова перевірка: права могли змінитися, поки вікно було відкрите.
        if (_currentUser is null || !_userService.IsAdmin(_currentUser.UserName))
        {
            Dialogs.Error(this, "Панель доступна лише адміністраторам.");
            RefreshCurrentUser();
            return;
        }

        using var form = new AdminForm(_userService, _currentUser);
        form.ShowDialog(this);
        RefreshCurrentUser();   // роль поточного користувача могла змінитися
    }

    private void ShowCombinations()
    {
        using var form = new CombinationsForm();
        form.ShowDialog(this);
    }

    private void ShowAbout() =>
        MessageBox.Show(this,
            $"Програму розробив:\n\nстудент групи {AppInfo.AuthorGroup}\n{AppInfo.AuthorLastName} {AppInfo.AuthorFirstName}",
            "Про автора", MessageBoxButtons.OK, MessageBoxIcon.Information);

    /// <summary>Перечитує дані поточного користувача (наприклад, після зміни паролю).</summary>
    private void RefreshCurrentUser()
    {
        if (_currentUser is not null)
            _currentUser = _userService.FindUser(_currentUser.UserName);
        UpdateUiState();
    }
}
