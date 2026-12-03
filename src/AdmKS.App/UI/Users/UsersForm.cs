// ============================================================================
// Файл: UI/Users/UsersForm.cs
// Призначення: ВІКНО «БАЗА ДАНИХ КОРИСТУВАЧІВ».
//
//   • таблиця всіх користувачів: ім'я, роль, рівень доступу (Лаб. №2),
//     чи задано пароль, тип паролю, дати;
//   • кнопки «Додати користувача», «Створити пароль», «Змінити пароль»
//     (зміна — з поточним паролем; тип паролю змінює лише адміністратор);
//   • [Лаб. №2] при додаванні користувача адміністратор одразу призначає йому
//     рівень доступу (мандатна модель); якщо додає звичайний користувач —
//     рівень лишається непризначеним, доки його не призначить адміністратор;
//   • внизу — шлях до файлу бази.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>
/// Перегляд бази даних користувачів, додавання нових користувачів,
/// створення та зміна паролів.
/// </summary>
public sealed class UsersForm : Form
{
    private readonly UserService _userService;
    private readonly AccessControlService _accessService;   // [Лаб. №2] призначення рівня доступу
    private readonly User _actor;     // користувач, який увійшов у програму

    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = SystemColors.Window,
    };

    private readonly Button _addButton = new() { Text = "Додати користувача…" };
    private readonly Button _setPasswordButton = new() { Text = "Створити пароль…" };
    private readonly Button _changePasswordButton = new() { Text = "Змінити пароль…" };
    private readonly Button _closeButton = new() { Text = "Закрити", DialogResult = DialogResult.Cancel };

    public UsersForm(UserService userService, AccessControlService accessService, User actor)
    {
        _userService = userService;
        _accessService = accessService;
        _actor = actor;

        Text = $"База даних користувачів — {AppInfo.WindowTitle}";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(920, 420);
        MinimumSize = new Size(640, 320);
        CancelButton = _closeButton;

        _grid.Columns.Add("UserName", "Ім'я користувача");
        _grid.Columns.Add("Role", "Роль");
        _grid.Columns.Add("Clearance", "Рівень доступу");
        _grid.Columns.Add("HasPassword", "Пароль задано");
        _grid.Columns.Add("Policy", "Тип паролю");
        _grid.Columns.Add("Created", "Створено");
        _grid.Columns.Add("Changed", "Пароль змінено");
        _grid.SelectionChanged += (_, _) => UpdateButtons();

        var buttons = Dialogs.CreateButtonRow(_addButton, _setPasswordButton, _changePasswordButton, _closeButton);
        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8);

        // Поле лише для читання замість Label: довгий шлях не обрізається, його можна скопіювати.
        var locationLabel = new TextBox
        {
            Dock = DockStyle.Bottom,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = SystemColors.Control,
            ForeColor = SystemColors.GrayText,
            TabStop = false,
            Text = $"Файл бази даних: {_userService.DatabaseLocation}",
        };

        // Порядок важливий: елемент із Dock = Fill додається першим.
        Controls.Add(_grid);
        Controls.Add(locationLabel);
        Controls.Add(buttons);

        _addButton.Click += (_, _) => AddUser();
        _setPasswordButton.Click += (_, _) => EditPassword(PasswordFormMode.Create);
        _changePasswordButton.Click += (_, _) => EditPassword(PasswordFormMode.Change);

        RefreshGrid();
    }

    private User? SelectedUser =>
        _grid.CurrentRow?.Cells[0].Value is string name ? _userService.FindUser(name) : null;

    /// <summary>
    /// [Лаб. №3–4] Стовпець доступу залежить від технології: мандатна — рівень доступу,
    /// дискреційна — на скільки ресурсів користувач має права в матриці доступу,
    /// рольова — призначені ролі доступу.
    /// </summary>
    private string AccessColumnValue(User user) => _accessService.Technology switch
    {
        AccessControlTechnology.Discretionary => $"ресурсів: {_accessService.GetCapabilities(user.UserName).Count}",
        AccessControlTechnology.RoleBased => _accessService.GetUserRoles(user.UserName) is { Count: > 0 } roles
            ? string.Join(", ", roles.Select(r => r.Name))
            : "— не призначено —",
        _ => user.Clearance.ToDisplayName(),
    };

    private void RefreshGrid(string? selectUserName = null)
    {
        _grid.Columns["Clearance"]!.HeaderText = _accessService.Technology switch
        {
            AccessControlTechnology.Discretionary => "Права в матриці доступу",
            AccessControlTechnology.RoleBased => "Ролі доступу",
            _ => "Рівень доступу",
        };
        _grid.Rows.Clear();
        foreach (var user in _userService.GetUsers())
        {
            int index = _grid.Rows.Add(
                user.UserName,
                user.RoleName,
                AccessColumnValue(user),
                user.HasPassword ? "Так" : "Ні",
                user.HasPassword ? user.PasswordPolicy.ToDisplayName() : "—",
                user.CreatedAt.ToString("g"),
                user.PasswordChangedAt?.ToString("g") ?? "—");

            if (string.Equals(user.UserName, selectUserName, StringComparison.OrdinalIgnoreCase))
                _grid.CurrentCell = _grid.Rows[index].Cells[0];
        }
        UpdateButtons();
    }

    /// <summary>«Створити» — лише для користувачів без паролю, «Змінити» — лише з паролем.</summary>
    private void UpdateButtons()
    {
        var user = SelectedUser;
        _setPasswordButton.Enabled = user is { HasPassword: false };
        _changePasswordButton.Enabled = user is { HasPassword: true };
    }

    private void AddUser()
    {
        string? userName = Dialogs.Prompt(this, "Новий користувач", "Ім'я нового користувача:");
        if (userName is null)
            return;

        var result = _userService.AddUser(userName);
        if (!result.Success)
        {
            Dialogs.Error(this, result.Message);
            return;
        }

        RefreshGrid(userName);
        AssignClearanceToNewUser(userName);

        if (Dialogs.Confirm(this, result.Message + "\n\nСтворити пароль для нового користувача зараз?"))
            EditPassword(PasswordFormMode.Create);
    }

    /// <summary>
    /// [Лаб. №2] Зіставлення новому суб'єкту класифікаційної мітки: адміністратор
    /// одразу обирає рівень доступу. Якщо користувача додав не адміністратор,
    /// рівень лишається непризначеним (доступу до ресурсів немає).
    /// </summary>
    private void AssignClearanceToNewUser(string userName)
    {
        // [Лаб. №3] При дискреційній технології новому користувачу надаються права в матриці доступу.
        if (_accessService.Technology == AccessControlTechnology.Discretionary)
        {
            AssignRightsToNewUser(userName);
            return;
        }
        // [Лаб. №4] При рольовій технології новому користувачу призначаються ролі.
        if (_accessService.Technology == AccessControlTechnology.RoleBased)
        {
            AssignRolesToNewUser(userName);
            return;
        }
        if (_accessService.Technology != AccessControlTechnology.Mandatory)
            return;

        if (!_userService.IsAdmin(_actor.UserName))
        {
            Dialogs.Info(this, $"Рівень доступу для «{userName}» ще не призначено: до ресурсів каталогу Data " +
                               "він не матиме доступу, доки рівень не призначить адміністратор.");
            return;
        }

        var level = Dialogs.ChooseLevel(this, "Рівень доступу нового користувача",
            $"Оберіть рівень доступу (мандатна модель) для нового користувача «{userName}»:", SecurityLevel.Unclassified);
        if (level is null)
            return;

        var result = _accessService.SetUserClearance(_actor.UserName, userName, level.Value);
        if (!result.Success)
            Dialogs.Error(this, result.Message);
        RefreshGrid(userName);
    }

    /// <summary>
    /// [Лаб. №3] Новий користувач у дискреційній моделі не має жодних прав (порожній рядок
    /// матриці). Адміністратору одразу відкривається вікно матриці на списку повноважень
    /// нового користувача, де можна надати йому права.
    /// </summary>
    private void AssignRightsToNewUser(string userName)
    {
        if (!_userService.IsAdmin(_actor.UserName))
        {
            Dialogs.Info(this, $"У «{userName}» ще немає прав на ресурси каталогу Data: " +
                               "їх надає власник ресурсу або адміністратор.");
            return;
        }

        if (!Dialogs.Confirm(this, $"У нового користувача «{userName}» ще немає прав у матриці доступу.\n" +
                                   "Надати йому права на ресурси зараз?"))
            return;

        using var form = new DiscretionaryAdminForm(_accessService, _actor);
        form.Shown += (_, _) =>
        {
            form.SelectUser(userName);
            form.EditRights(userName, null);
        };
        form.ShowDialog(this);
    }

    /// <summary>
    /// [Лаб. №4] Новий користувач у рольовій моделі не має жодної ролі, а отже й доступу.
    /// Адміністратору одразу пропонується призначити йому ролі.
    /// </summary>
    private void AssignRolesToNewUser(string userName)
    {
        if (!_userService.IsAdmin(_actor.UserName))
        {
            Dialogs.Info(this, $"Користувачу «{userName}» ще не призначено жодної ролі: до ресурсів каталогу Data " +
                               "він не матиме доступу, доки роль не призначить адміністратор.");
            return;
        }

        if (!Dialogs.Confirm(this, $"Новому користувачу «{userName}» ще не призначено жодної ролі.\nПризначити ролі зараз?"))
            return;

        RoleBasedAdminForm.ShowUserRolesDialog(this, _accessService, _actor.UserName, userName);
        RefreshGrid(userName);
    }

    private void EditPassword(PasswordFormMode mode)
    {
        if (SelectedUser is not { } user)
            return;

        using var form = new PasswordForm(_userService, _actor, user, mode);
        if (form.ShowDialog(this) == DialogResult.OK)
            RefreshGrid(user.UserName);
    }
}
