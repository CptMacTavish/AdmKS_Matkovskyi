// ============================================================================
// Файл: UI/RoleBased/RolePermissionDialog.cs
// Призначення: ДІАЛОГ «ПРИВІЛЕЙ РОЛІ» (Лаб. №4) — права ролі на один ресурс:
//   r — перегляд, w — редагування і збереження, e — виконання; доступні лише права,
//   що мають сенс для типу файлу (для .exe — лише e); w автоматично вмикає r.
//   Зняті всі прапорці — привілей відкликається.
// Діалог лише збирає дані; зберігає їх AccessControlService.SetRolePermission().
// ============================================================================

using AdmKS.Models;

namespace AdmKS.UI;

/// <summary>Діалог введення привілею ролі на ресурс.</summary>
public sealed class RolePermissionDialog : Form
{
    private readonly ComboBox _roleCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly ComboBox _resourceCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly CheckBox _readCheck = new() { Text = "r — перегляд", AutoSize = true };
    private readonly CheckBox _writeCheck = new() { Text = "w — редагування і збереження", AutoSize = true };
    private readonly CheckBox _executeCheck = new() { Text = "e — виконання", AutoSize = true };
    private readonly Label _inheritedLabel = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(300, 0) };
    private readonly Func<string, string, string> _inheritedText;
    private readonly Func<string, string, DiscretionaryRight> _ownRights;
    private readonly IReadOnlyList<Resource> _resources;

    /// <param name="ownRights">Власні права ролі на ресурс (для початкових значень).</param>
    /// <param name="inheritedText">Опис успадкованих прав ролі на ресурс (лише для інформації).</param>
    public RolePermissionDialog(IReadOnlyList<string> roleNames, IReadOnlyList<Resource> resources,
                                string? roleName, string? fileName,
                                Func<string, string, DiscretionaryRight> ownRights,
                                Func<string, string, string> inheritedText)
    {
        _resources = resources;
        _ownRights = ownRights;
        _inheritedText = inheritedText;
        Text = "Привілей ролі на ресурс";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(470, 250);

        _roleCombo.Items.AddRange([.. roleNames]);
        _resourceCombo.Items.AddRange([.. resources.Select(r => r.FileName)]);
        _roleCombo.SelectedItem = roleName ?? roleNames.FirstOrDefault();
        _resourceCombo.SelectedItem = fileName ?? resources.FirstOrDefault()?.FileName;
        _roleCombo.SelectedIndexChanged += (_, _) => LoadCurrent();
        _resourceCombo.SelectedIndexChanged += (_, _) => LoadCurrent();
        _writeCheck.CheckedChanged += (_, _) => { if (_writeCheck.Checked) _readCheck.Checked = true; };
        _readCheck.CheckedChanged += (_, _) => { if (!_readCheck.Checked) _writeCheck.Checked = false; };

        var grid = new TableLayoutPanel { ColumnCount = 2, Padding = new Padding(12), Dock = DockStyle.Fill };
        grid.Controls.Add(new Label { Text = "Роль:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        grid.Controls.Add(_roleCombo);
        grid.Controls.Add(new Label { Text = "Ресурс (об'єкт):", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        grid.Controls.Add(_resourceCombo);
        var rightsPanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        rightsPanel.Controls.AddRange([_readCheck, _writeCheck, _executeCheck]);
        grid.Controls.Add(new Label { Text = "Права ролі:", AutoSize = true, Margin = new Padding(3, 5, 3, 3) });
        grid.Controls.Add(rightsPanel);
        grid.Controls.Add(new Label { Text = "", AutoSize = true });
        grid.Controls.Add(_inheritedLabel);

        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK };
        var cancelButton = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel };
        var buttons = Dialogs.CreateButtonRow(okButton, cancelButton);
        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8);

        Controls.Add(grid);
        Controls.Add(buttons);
        AcceptButton = okButton;
        CancelButton = cancelButton;

        LoadCurrent();
    }

    public string? SelectedRole => _roleCombo.SelectedItem as string;

    public string? SelectedResource => _resourceCombo.SelectedItem as string;

    /// <summary>Вибрані права (None — відкликати привілей).</summary>
    public DiscretionaryRight SelectedRights =>
        (_readCheck.Checked && _readCheck.Enabled ? DiscretionaryRight.Read : 0) |
        (_writeCheck.Checked && _writeCheck.Enabled ? DiscretionaryRight.Write : 0) |
        (_executeCheck.Checked && _executeCheck.Enabled ? DiscretionaryRight.Execute : 0);

    /// <summary>Заповнення прав програмно (для демонстрації).</summary>
    public void SetRights(DiscretionaryRight rights)
    {
        _readCheck.Checked = rights.HasFlag(DiscretionaryRight.Read);
        _writeCheck.Checked = rights.HasFlag(DiscretionaryRight.Write);
        _executeCheck.Checked = rights.HasFlag(DiscretionaryRight.Execute);
    }

    /// <summary>Показує поточні власні права ролі на ресурс і вмикає лише доречні права.</summary>
    private void LoadCurrent()
    {
        var kind = _resources.FirstOrDefault(r => r.FileName == SelectedResource)?.Kind ?? ResourceKind.Text;
        bool exe = kind == ResourceKind.Executable;
        _readCheck.Enabled = !exe;
        _writeCheck.Enabled = !exe;
        _executeCheck.Enabled = exe;

        if (SelectedRole is { } role && SelectedResource is { } file)
        {
            SetRights(_ownRights(role, file));
            _inheritedLabel.Text = _inheritedText(role, file);
        }
    }
}
