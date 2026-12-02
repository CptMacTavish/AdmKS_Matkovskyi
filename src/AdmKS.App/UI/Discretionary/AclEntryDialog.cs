// ============================================================================
// Файл: UI/Discretionary/AclEntryDialog.cs
// Призначення: ДІАЛОГ «ПРАВА ДОСТУПУ» (Лаб. №3) — введення однієї комірки
// матриці доступу: користувач, ресурс, права та обмеження за часом.
//
//   • прапорці прав: r — перегляд, w — редагування і збереження, e — виконання;
//     доступні лише ті, що мають сенс для типу файлу (для .exe — лише e);
//     w автоматично вмикає r;
//   • «Обмежити доступ за часом»: дні тижня (Пн … Нд) і, НЕОБОВ'ЯЗКОВО, проміжок
//     годин «з … до …» (прапорець «Обмежити години»); без годин право діє цілу
//     добу у вибрані дні.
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
    private readonly CheckBox _timeCheck = new() { Text = "Обмежити доступ за часом", AutoSize = true, Margin = new Padding(3, 12, 3, 3) };
    private readonly Dictionary<DayOfWeek, CheckBox> _dayChecks = [];
    private readonly CheckBox _hoursCheck = new() { Text = "Обмежити години:", AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    private readonly DateTimePicker _fromPicker = TimePicker();
    private readonly DateTimePicker _toPicker = TimePicker();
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
        _timeCheck.CheckedChanged += (_, _) => UpdateTimeBoxes();
        _hoursCheck.CheckedChanged += (_, _) => UpdateTimeBoxes();

        var grid = new TableLayoutPanel { ColumnCount = 2, Padding = new Padding(12), Dock = DockStyle.Fill };
        grid.Controls.Add(new Label { Text = "Користувач (суб'єкт):", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        grid.Controls.Add(_userCombo);
        grid.Controls.Add(new Label { Text = "Ресурс (об'єкт):", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        grid.Controls.Add(_resourceCombo);

        var rightsPanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        rightsPanel.Controls.AddRange([_readCheck, _writeCheck, _executeCheck]);
        grid.Controls.Add(new Label { Text = "Права:", AutoSize = true, Margin = new Padding(3, 5, 3, 3) });
        grid.Controls.Add(rightsPanel);

        grid.Controls.Add(new Label { Text = "", AutoSize = true });
        grid.Controls.Add(_timeCheck);

        var daysPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        foreach (var day in TimeRestriction.WeekOrder)
        {
            var check = new CheckBox { Text = TimeRestriction.DayShortName(day), AutoSize = true };
            _dayChecks[day] = check;
            daysPanel.Controls.Add(check);
        }
        grid.Controls.Add(new Label { Text = "Дні тижня:", AutoSize = true, Margin = new Padding(3, 6, 3, 3) });
        grid.Controls.Add(daysPanel);

        var hoursPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        hoursPanel.Controls.Add(_hoursCheck);
        hoursPanel.Controls.Add(new Label { Text = "з", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        hoursPanel.Controls.Add(_fromPicker);
        hoursPanel.Controls.Add(new Label { Text = "до", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        hoursPanel.Controls.Add(_toPicker);
        grid.Controls.Add(new Label { Text = "Години:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        grid.Controls.Add(hoursPanel);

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
            if (DialogResult == DialogResult.OK && _timeCheck.Checked && !_dayChecks.Values.Any(c => c.Checked))
            {
                Dialogs.Error(this, "Оберіть хоча б один день тижня або зніміть прапорець «Обмежити доступ за часом».");
                e.Cancel = true;
            }
        };

        // Початкові значення: поточний запис або «робочий час» для нового обмеження.
        SetValues(current?.Rights ?? DiscretionaryRight.None, current?.Time);
        if (current?.Time is null)
        {
            foreach (var (day, check) in _dayChecks)
                check.Checked = TimeRestriction.WorkDays.Contains(day);
            _hoursCheck.Checked = true;
            _fromPicker.Value = DateTime.Today.AddHours(8);
            _toPicker.Value = DateTime.Today.AddHours(18);
        }

        UpdateRightBoxes();
        UpdateTimeBoxes();
    }

    private static DateTimePicker TimePicker() => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "HH:mm",
        ShowUpDown = true,
        Width = 70,
    };

    /// <summary>Вибраний користувач.</summary>
    public string? SelectedUser => _userCombo.SelectedItem as string;

    /// <summary>Вибраний ресурс.</summary>
    public string? SelectedResource => _resourceCombo.SelectedItem as string;

    /// <summary>Вибрані права.</summary>
    public DiscretionaryRight SelectedRights =>
        (_readCheck.Checked && _readCheck.Enabled ? DiscretionaryRight.Read : 0) |
        (_writeCheck.Checked && _writeCheck.Enabled ? DiscretionaryRight.Write : 0) |
        (_executeCheck.Checked && _executeCheck.Enabled ? DiscretionaryRight.Execute : 0);

    /// <summary>Обмеження за часом або null. Години — лише якщо ввімкнено «Обмежити години».</summary>
    public TimeRestriction? SelectedTime => !_timeCheck.Checked ? null : new TimeRestriction
    {
        Days = [.. _dayChecks.Where(d => d.Value.Checked).Select(d => d.Key)],
        From = _hoursCheck.Checked ? _fromPicker.Value.TimeOfDay : null,
        To = _hoursCheck.Checked ? _toPicker.Value.TimeOfDay : null,
    };

    /// <summary>Заповнення полів програмно (також для демонстрації).</summary>
    public void SetValues(DiscretionaryRight rights, TimeRestriction? time)
    {
        _readCheck.Checked = rights.HasFlag(DiscretionaryRight.Read);
        _writeCheck.Checked = rights.HasFlag(DiscretionaryRight.Write);
        _executeCheck.Checked = rights.HasFlag(DiscretionaryRight.Execute);
        _timeCheck.Checked = time is not null;
        if (time is not null)
        {
            foreach (var (day, check) in _dayChecks)
                check.Checked = time.Days.Count == 0 || time.Days.Contains(day);
            _hoursCheck.Checked = time.HasHours;
            _fromPicker.Value = DateTime.Today + (time.From ?? TimeSpan.FromHours(8));
            _toPicker.Value = DateTime.Today + (time.To ?? TimeSpan.FromHours(18));
        }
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

    private void UpdateTimeBoxes()
    {
        foreach (var check in _dayChecks.Values)
            check.Enabled = _timeCheck.Checked;
        _hoursCheck.Enabled = _timeCheck.Checked;
        _fromPicker.Enabled = _timeCheck.Checked && _hoursCheck.Checked;
        _toPicker.Enabled = _timeCheck.Checked && _hoursCheck.Checked;
    }
}
