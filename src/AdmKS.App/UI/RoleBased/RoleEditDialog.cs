// ============================================================================
// Файл: UI/RoleBased/RoleEditDialog.cs
// Призначення: ДІАЛОГ «РОЛЬ» (Лаб. №4) — створення нової або зміна існуючої ролі:
//
//   • назва та опис ролі;
//   • «Успадковує привілеї ролей» — ієрархія ролей: роль отримує всі привілеї
//     вибраних (молодших) ролей;
//   • «Обмежити час дії ролі» — дні тижня і, необов'язково, години, коли роль
//     активна (спільний елемент TimeRestrictionEditor).
// Діалог лише збирає дані; зберігає їх AccessControlService.CreateRole() / UpdateRole().
// ============================================================================

using AdmKS.Models;

namespace AdmKS.UI;

/// <summary>Діалог введення ролі.</summary>
public sealed class RoleEditDialog : Form
{
    private readonly TextBox _nameBox = new() { Width = 330 };
    private readonly TextBox _descriptionBox = new() { Width = 330 };
    private readonly CheckedListBox _inheritsList = new() { Width = 330, Height = 76, CheckOnClick = true };
    private readonly TimeRestrictionEditor _timeEditor = new("Обмежити час дії ролі");

    /// <param name="otherRoles">Ролі, які можна успадкувати (без поточної).</param>
    /// <param name="current">Роль, що змінюється; null — нова роль.</param>
    public RoleEditDialog(IReadOnlyList<Role> otherRoles, Role? current)
    {
        Text = current is null ? "Нова роль" : $"Роль «{current.Name}»";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(580, 380);

        foreach (var role in otherRoles)
            _inheritsList.Items.Add(role.Name, current?.Inherits.Contains(role.Name, StringComparer.OrdinalIgnoreCase) == true);

        var grid = new TableLayoutPanel { ColumnCount = 2, Padding = new Padding(12), Dock = DockStyle.Fill };
        grid.Controls.Add(new Label { Text = "Назва ролі:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        grid.Controls.Add(_nameBox);
        grid.Controls.Add(new Label { Text = "Опис:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        grid.Controls.Add(_descriptionBox);
        grid.Controls.Add(new Label { Text = "Успадковує привілеї\nролей:", AutoSize = true, Margin = new Padding(3, 5, 3, 3) });
        grid.Controls.Add(_inheritsList);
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

        FormClosing += (_, e) =>
        {
            if (DialogResult != DialogResult.OK)
                return;
            if (RoleName.Length == 0)
            {
                Dialogs.Error(this, "Вкажіть назву ролі.");
                e.Cancel = true;
            }
            else if (!_timeEditor.ValidateInput(this))
            {
                e.Cancel = true;
            }
        };

        _nameBox.Text = current?.Name ?? "";
        _descriptionBox.Text = current?.Description ?? "";
        _timeEditor.Value = current?.Time;
    }

    public string RoleName => _nameBox.Text.Trim();

    public string RoleDescription => _descriptionBox.Text.Trim();

    /// <summary>Вибрані успадковані ролі.</summary>
    public IReadOnlyList<string> SelectedInherits => _inheritsList.CheckedItems.Cast<string>().ToList();

    /// <summary>Час дії ролі або null (роль активна завжди).</summary>
    public TimeRestriction? SelectedTime => _timeEditor.Value;

    /// <summary>Заповнення полів програмно (для демонстрації).</summary>
    public void SetValues(string name, string description, IEnumerable<string> inherits, TimeRestriction? time)
    {
        _nameBox.Text = name;
        _descriptionBox.Text = description;
        var set = inherits.ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _inheritsList.Items.Count; i++)
            _inheritsList.SetItemChecked(i, set.Contains((string)_inheritsList.Items[i]));
        _timeEditor.Value = time;
    }
}
