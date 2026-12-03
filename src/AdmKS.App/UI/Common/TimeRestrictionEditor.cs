// ============================================================================
// Файл: UI/Common/TimeRestrictionEditor.cs
// Призначення: ЕЛЕМЕНТ «ОБМЕЖЕННЯ ЗА ЧАСОМ» (Лаб. №3–4) — спільний для діалогу
// прав матриці доступу (AclEntryDialog) і діалогу ролі (RoleEditDialog).
//
//   • прапорець «Обмежити …» вмикає обмеження;
//   • дні тижня (Пн … Нд);
//   • НЕОБОВ'ЯЗКОВИЙ проміжок годин «з … до …» (прапорець «Обмежити години»);
//     без годин обмеження діє цілу добу у вибрані дні.
// Елемент лише збирає дані (Value); перевіряє і зберігає їх AccessControlService.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.UI;

/// <summary>Редактор обмеження за часом: дні тижня + необов'язкові години.</summary>
public sealed class TimeRestrictionEditor : UserControl
{
    private readonly TableLayoutPanel _layout = new() { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
    private readonly CheckBox _enabledCheck = new() { AutoSize = true, Margin = new Padding(3, 12, 3, 3) };
    private readonly Dictionary<DayOfWeek, CheckBox> _dayChecks = [];
    private readonly CheckBox _hoursCheck = new() { Text = "Обмежити години:", AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    private readonly DateTimePicker _fromPicker = TimePicker();
    private readonly DateTimePicker _toPicker = TimePicker();

    public TimeRestrictionEditor(string checkText)
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = Padding.Empty;
        _enabledCheck.Text = checkText;

        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _layout.Controls.Add(new Label { Text = "", AutoSize = true });
        _layout.Controls.Add(_enabledCheck);

        var daysPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        foreach (var day in TimeRestriction.WeekOrder)
        {
            var check = new CheckBox { Text = TimeRestriction.DayShortName(day), AutoSize = true };
            _dayChecks[day] = check;
            daysPanel.Controls.Add(check);
        }
        _layout.Controls.Add(new Label { Text = "Дні тижня:", AutoSize = true, Margin = new Padding(3, 6, 3, 3) });
        _layout.Controls.Add(daysPanel);

        var hoursPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        hoursPanel.Controls.Add(_hoursCheck);
        hoursPanel.Controls.Add(new Label { Text = "з", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        hoursPanel.Controls.Add(_fromPicker);
        hoursPanel.Controls.Add(new Label { Text = "до", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        hoursPanel.Controls.Add(_toPicker);
        _layout.Controls.Add(new Label { Text = "Години:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        _layout.Controls.Add(hoursPanel);

        Controls.Add(_layout);

        _enabledCheck.CheckedChanged += (_, _) => UpdateBoxes();
        _hoursCheck.CheckedChanged += (_, _) => UpdateBoxes();
        Value = null;
    }

    private static DateTimePicker TimePicker() => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "HH:mm",
        ShowUpDown = true,
        Width = 70,
    };

    /// <summary>
    /// Ширина стовпця підписів — щоб дні й години стояли рівно під полями вікна,
    /// у яке вставлено елемент.
    /// </summary>
    public int LabelWidth
    {
        set
        {
            _layout.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, value);
        }
    }

    /// <summary>
    /// Обмеження за часом або null (прапорець знято). Години — лише якщо ввімкнено
    /// «Обмежити години». Порожній (null) стан показує «робочий час» як підказку.
    /// </summary>
    public TimeRestriction? Value
    {
        get => !_enabledCheck.Checked ? null : new TimeRestriction
        {
            Days = [.. _dayChecks.Where(d => d.Value.Checked).Select(d => d.Key)],
            From = _hoursCheck.Checked ? _fromPicker.Value.TimeOfDay : null,
            To = _hoursCheck.Checked ? _toPicker.Value.TimeOfDay : null,
        };
        set
        {
            _enabledCheck.Checked = value is not null;
            foreach (var (day, check) in _dayChecks)
                check.Checked = value is null ? TimeRestriction.WorkDays.Contains(day) : value.Days.Count == 0 || value.Days.Contains(day);
            _hoursCheck.Checked = value is null || value.HasHours;
            _fromPicker.Value = DateTime.Today + (value?.From ?? TimeSpan.FromHours(8));
            _toPicker.Value = DateTime.Today + (value?.To ?? TimeSpan.FromHours(18));
            UpdateBoxes();
        }
    }

    /// <summary>Обмеження без жодного дня тижня не має сенсу. true — дані коректні.</summary>
    public bool ValidateInput(IWin32Window owner)
    {
        if (!_enabledCheck.Checked || _dayChecks.Values.Any(c => c.Checked))
            return true;
        Dialogs.Error(owner, $"Оберіть хоча б один день тижня або зніміть прапорець «{_enabledCheck.Text}».");
        return false;
    }

    private void UpdateBoxes()
    {
        foreach (var check in _dayChecks.Values)
            check.Enabled = _enabledCheck.Checked;
        _hoursCheck.Enabled = _enabledCheck.Checked;
        _fromPicker.Enabled = _enabledCheck.Checked && _hoursCheck.Checked;
        _toPicker.Enabled = _enabledCheck.Checked && _hoursCheck.Checked;
    }
}
