// ============================================================================
// Файл: UI/Discretionary/AclEntryDialog.cs
// Призначення: ДІАЛОГ «ПРАВА ДОСТУПУ» (Лаб. №3) — введення однієї комірки
// матриці доступу: користувач, ресурс, права та обмеження за часом.
//
//   • прапорці прав: r — перегляд, w — редагування і збереження, e — виконання;
//     доступні лише ті, що мають сенс для типу файлу (для .exe — лише e);
//     w автоматично вмикає r;
//   • «Обмежити доступ за часом» (спільний елемент TimeRestrictionEditor): дні
//     тижня і, НЕОБОВ'ЯЗКОВО, проміжок годин «з … до …»; без годин право діє
//     цілу добу у вибрані дні.
// Діалог лише збирає дані; зберігає їх AccessControlService.SetAccessRights().
// ============================================================================

using AdmKS.Models;

namespace AdmKS.UI;

/// <summary>Діалог введення прав користувача на ресурс.</summary>
public sealed class AclEntryDialog : Form
{
    private readonly ComboBox _userCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly ComboBox _resourceCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly CheckBox _readCheck = new() { Text = "r — перегляд", AutoSize = true };
    private readonly CheckBox _writeCheck = new() { Text = "w — редагування і збереження", AutoSize = true };
    private readonly CheckBox _executeCheck = new() { Text = "e — виконання", AutoSize = true };
    private readonly TimeRestrictionEditor _timeEditor = new("Обмежити доступ за часом");
    private readonly IReadOnlyList<Resource> _resources;

    public AclEntryDialog(IReadOnlyList<string> userNames, IReadOnlyList<Resource> resources,
                          string? userName, string? fileName, AclEntry? current)
    {
        _resources = resources;
        Text = "Права доступу (комірка матриці доступу)";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(560, 330);

        _userCombo.Items.AddRange([.. userNames]);
        _resourceCombo.Items.AddRange([.. resources.Select(r => r.FileName)]);
        _userCombo.SelectedItem = userName ?? userNames.FirstOrDefault();
        _resourceCombo.SelectedItem = fileName ?? resources.FirstOrDefault()?.FileName;
        _resourceCombo.SelectedIndexChanged += (_, _) => UpdateRightBoxes();
        _writeCheck.CheckedChanged += (_, _) => { if (_writeCheck.Checked) _readCheck.Checked = true; };
        _readCheck.CheckedChanged += (_, _) => { if (!_readCheck.Checked) _writeCheck.Checked = false; };

        var grid = new TableLayoutPanel { ColumnCount = 2, Padding = new Padding(12), Dock = DockStyle.Fill };
        grid.Controls.Add(new Label { Text = "Користувач (суб'єкт):", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        grid.Controls.Add(_userCombo);
        grid.Controls.Add(new Label { Text = "Ресурс (об'єкт):", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        grid.Controls.Add(_resourceCombo);

        var rightsPanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        rightsPanel.Controls.AddRange([_readCheck, _writeCheck, _executeCheck]);
        grid.Controls.Add(new Label { Text = "Права:", AutoSize = true, Margin = new Padding(3, 5, 3, 3) });
        grid.Controls.Add(rightsPanel);

        // Обмеження за часом займає обидва стовпці; підписи вирівнюються зі стовпцем вікна.
        grid.Controls.Add(_timeEditor);
        grid.SetColumnSpan(_timeEditor, 2);
        Load += (_, _) => _timeEditor.LabelWidth = grid.GetColumnWidths()[0];

        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK };
        var cancelButton = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel };
        var buttons = Dialogs.CreateButtonRow(okButton, cancelButton);
        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8);

        Controls.Add(grid);
        Controls.Add(buttons);
        AcceptButton = okButton;
        CancelButton = cancelButton;

        // Обмеження за часом без жодного дня тижня не має сенсу — не закриваємо діалог.
        FormClosing += (_, e) =>
        {
            if (DialogResult == DialogResult.OK && !_timeEditor.ValidateInput(this))
                e.Cancel = true;
        };

        // Початкові значення: поточний запис або «робочий час» як підказка для нового обмеження.
        SetValues(current?.Rights ?? DiscretionaryRight.None, current?.Time);
        UpdateRightBoxes();
    }

    /// <summary>Вибраний користувач.</summary>
    public string? SelectedUser => _userCombo.SelectedItem as string;

    /// <summary>Вибраний ресурс.</summary>
    public string? SelectedResource => _resourceCombo.SelectedItem as string;

    /// <summary>Вибрані права.</summary>
    public DiscretionaryRight SelectedRights =>
        (_readCheck.Checked && _readCheck.Enabled ? DiscretionaryRight.Read : 0) |
        (_writeCheck.Checked && _writeCheck.Enabled ? DiscretionaryRight.Write : 0) |
        (_executeCheck.Checked && _executeCheck.Enabled ? DiscretionaryRight.Execute : 0);

    /// <summary>Обмеження за часом або null.</summary>
    public TimeRestriction? SelectedTime => _timeEditor.Value;

    /// <summary>Заповнення полів програмно (також для демонстрації).</summary>
    public void SetValues(DiscretionaryRight rights, TimeRestriction? time)
    {
        _readCheck.Checked = rights.HasFlag(DiscretionaryRight.Read);
        _writeCheck.Checked = rights.HasFlag(DiscretionaryRight.Write);
        _executeCheck.Checked = rights.HasFlag(DiscretionaryRight.Execute);
        _timeEditor.Value = time;
    }

    /// <summary>Вмикає лише права, що мають сенс для типу вибраного ресурсу.</summary>
    private void UpdateRightBoxes()
    {
        var kind = _resources.FirstOrDefault(r => r.FileName == SelectedResource)?.Kind ?? ResourceKind.Text;
        bool exe = kind == ResourceKind.Executable;
        _readCheck.Enabled = !exe;
        _writeCheck.Enabled = !exe;
        _executeCheck.Enabled = exe;
    }
}
