// ============================================================================
// Файл: UI/RoleBased/UserRolesDialog.cs
// Призначення: ДІАЛОГ «РОЛІ КОРИСТУВАЧА» (Лаб. №4) — призначення ролей користувачу
// (множина UA): позначені ролі будуть призначені, зняті позначки — ролі знято.
// Біля кожної ролі видно її опис і час дії. Використовується у вікні рольового
// розмежування та одразу після додавання нового користувача.
// Діалог лише збирає дані; зміни виконують AccessControlService.AssignRole() / RevokeRole().
// ============================================================================

using AdmKS.Models;

namespace AdmKS.UI;

/// <summary>Діалог вибору ролей користувача.</summary>
public sealed class UserRolesDialog : Form
{
    private readonly CheckedListBox _rolesList = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
    private readonly IReadOnlyList<Role> _roles;

    public UserRolesDialog(string userName, IReadOnlyList<Role> roles, IEnumerable<string> assigned)
    {
        _roles = roles;
        Text = $"Ролі користувача «{userName}»";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(560, 260);

        var set = assigned.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var role in roles)
            _rolesList.Items.Add($"{role.Name}   —   час дії: {role.TimeText}", set.Contains(role.Name));

        var header = new Label
        {
            Dock = DockStyle.Top,
            Height = 42,
            Padding = new Padding(10, 6, 10, 0),
            Text = $"Позначте ролі, які потрібно призначити користувачу «{userName}».\n" +
                   "Користувач отримує привілеї всіх своїх ролей, поки вони активні.",
        };
        var listPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 4, 10, 4) };
        listPanel.Controls.Add(_rolesList);

        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK };
        var cancelButton = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel };
        var buttons = Dialogs.CreateButtonRow(okButton, cancelButton);
        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8);

        Controls.Add(listPanel);
        Controls.Add(header);
        Controls.Add(buttons);
        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    /// <summary>Позначені ролі.</summary>
    public IReadOnlyList<string> SelectedRoles =>
        _rolesList.CheckedIndices.Cast<int>().Select(i => _roles[i].Name).ToList();

    /// <summary>Позначення ролей програмно (для демонстрації).</summary>
    public void SetSelected(IEnumerable<string> roleNames)
    {
        var set = roleNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _roles.Count; i++)
            _rolesList.SetItemChecked(i, set.Contains(_roles[i].Name));
    }
}
