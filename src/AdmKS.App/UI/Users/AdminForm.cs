// ============================================================================
// Файл: UI/Users/AdminForm.cs
// Призначення: ПАНЕЛЬ АДМІНІСТРАТОРА (доступна лише адміністраторам).
//
//   • таблиця всіх користувачів з роллю (адміністратор / користувач);
//     адміністратори виділені жирним шрифтом;
//   • «Надати права адміністратора» / «Забрати права адміністратора» —
//     керування пулом адміністраторів;
//   • «Змінити пароль…» — зміна паролю будь-якого користувача без знання
//     його поточного паролю, з можливістю змінити тип паролю.
// Права ще раз перевіряє UserService, тож вікно не може їх обійти.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

public sealed class AdminForm : Form
{
    private readonly UserService _userService;
    private readonly User _actor;     // адміністратор, який відкрив панель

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

    private readonly Button _grantButton = new() { Text = "Надати права адміністратора" };
    private readonly Button _revokeButton = new() { Text = "Забрати права адміністратора" };
    private readonly Button _passwordButton = new() { Text = "Змінити пароль…" };
    private readonly Button _closeButton = new() { Text = "Закрити", DialogResult = DialogResult.Cancel };

    public AdminForm(UserService userService, User actor)
    {
        _userService = userService;
        _actor = actor;

        Text = $"Панель адміністратора — {AppInfo.WindowTitle}";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(960, 420);
        MinimumSize = new Size(700, 320);
        CancelButton = _closeButton;

        _grid.Columns.Add("UserName", "Ім'я користувача");
        _grid.Columns.Add("Role", "Роль");
        _grid.Columns.Add("Clearance", "Рівень доступу");   // [Лаб. №2]
        _grid.Columns.Add("HasPassword", "Пароль задано");
        _grid.Columns.Add("Policy", "Тип паролю");
        _grid.Columns.Add("Changed", "Пароль змінено");
        _grid.SelectionChanged += (_, _) => UpdateButtons();

        var infoLabel = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 28,
            Padding = new Padding(8, 6, 8, 0),
            Text = $"Адміністратор: {actor.UserName}.  Адміністратори виділені жирним шрифтом.",
        };

        var buttons = Dialogs.CreateButtonRow(_grantButton, _revokeButton, _passwordButton, _closeButton);
        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8);

        // Порядок важливий: елемент із Dock = Fill додається першим.
        Controls.Add(_grid);
        Controls.Add(infoLabel);
        Controls.Add(buttons);

        _grantButton.Click += (_, _) => ChangeRole(makeAdmin: true);
        _revokeButton.Click += (_, _) => ChangeRole(makeAdmin: false);
        _passwordButton.Click += (_, _) => ResetPassword();

        RefreshGrid();
    }

    private User? SelectedUser =>
        _grid.CurrentRow?.Cells[0].Value is string name ? _userService.FindUser(name) : null;

    private void RefreshGrid(string? selectUserName = null)
    {
        _grid.Rows.Clear();
        foreach (var user in _userService.GetUsers())
        {
            int index = _grid.Rows.Add(
                user.UserName,
                user.RoleName,
                user.Clearance.ToDisplayName(),
                user.HasPassword ? "Так" : "Ні",
                user.HasPassword ? user.PasswordPolicy.ToDisplayName() : "—",
                user.PasswordChangedAt?.ToString("g") ?? "—");

            if (user.IsAdmin)
                _grid.Rows[index].DefaultCellStyle.Font = new Font(_grid.Font, FontStyle.Bold);

            if (string.Equals(user.UserName, selectUserName, StringComparison.OrdinalIgnoreCase))
                _grid.CurrentCell = _grid.Rows[index].Cells[0];
        }
        UpdateButtons();
    }

    /// <summary>«Надати» — лише для звичайних користувачів, «Забрати» — лише для адміністраторів.</summary>
    private void UpdateButtons()
    {
        var user = SelectedUser;
        _grantButton.Enabled = user is { IsAdmin: false };
        _revokeButton.Enabled = user is { IsAdmin: true };
        _passwordButton.Enabled = user is not null;
    }

    private void ChangeRole(bool makeAdmin)
    {
        if (SelectedUser is not { } user)
            return;

        bool self = string.Equals(user.UserName, _actor.UserName, StringComparison.OrdinalIgnoreCase);
        if (!makeAdmin && self &&
            !Dialogs.Confirm(this, "Ви забираєте права адміністратора у себе.\nПісля цього панель адміністратора стане недоступною. Продовжити?"))
            return;

        var result = _userService.SetAdministrator(_actor.UserName, user.UserName, makeAdmin);
        if (!result.Success)
        {
            Dialogs.Error(this, result.Message);
            return;
        }

        Dialogs.Info(this, result.Message);

        // Якщо адміністратор забрав права в себе — панель більше йому не доступна.
        if (!_userService.IsAdmin(_actor.UserName))
        {
            Close();
            return;
        }
        RefreshGrid(user.UserName);
    }

    private void ResetPassword()
    {
        if (SelectedUser is not { } user)
            return;

        using var form = new PasswordForm(_userService, _actor, user, PasswordFormMode.AdminReset);
        if (form.ShowDialog(this) == DialogResult.OK)
            RefreshGrid(user.UserName);
    }
}
