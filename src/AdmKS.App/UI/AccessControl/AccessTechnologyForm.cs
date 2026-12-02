// ============================================================================
// Файл: UI/AccessControl/AccessTechnologyForm.cs
// Призначення: ВІКНО «ТЕХНОЛОГІЯ РОЗМЕЖУВАННЯ ДОСТУПУ» (Лаб. №3, п. 2).
// Доступне лише адміністраторам.
//
//   • перемикачі: мандатне / дискреційне / рольове розмежування доступу
//     з коротким описом кожної технології;
//   • рольове розмежування поки недоступне (буде реалізоване пізніше);
//   • «Застосувати» викликає AccessControlService.SetTechnology(): після цього
//     монітор звернень приймає рішення лише за правилами вибраної технології,
//     а функції іншої технології стають недоступними.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>Вибір технології розмежування доступу.</summary>
public sealed class AccessTechnologyForm : Form
{
    private readonly AccessControlService _access;
    private readonly string _actor;
    private readonly Dictionary<AccessControlTechnology, RadioButton> _radios = [];

    public AccessTechnologyForm(AccessControlService access, User actor)
    {
        _access = access;
        _actor = actor.UserName;

        Text = $"Технологія розмежування доступу — {AppInfo.WindowTitle}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(660, 390);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(14) };
        layout.Controls.Add(new Label
        {
            Text = "Оберіть технологію, за якою додаток розмежовує доступ до ресурсів каталогу Data.\n" +
                   "Функції інших технологій буде вимкнено.",
            AutoSize = true,
            Margin = new Padding(3, 3, 3, 10),
        });

        foreach (var technology in Enum.GetValues<AccessControlTechnology>())
        {
            var radio = new RadioButton
            {
                Text = technology.ToDisplayName() + (technology.IsImplemented() ? "" : "  (буде реалізовано в наступній роботі)"),
                AutoSize = true,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Enabled = technology.IsImplemented(),
                Checked = technology == access.Technology,
                Margin = new Padding(3, 6, 3, 0),
            };
            _radios[technology] = radio;
            layout.Controls.Add(radio);
            layout.Controls.Add(new Label
            {
                Text = technology.Description(),
                AutoSize = true,
                MaximumSize = new Size(610, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(24, 0, 3, 6),
            });
        }

        var okButton = new Button { Text = "Застосувати" };
        var cancelButton = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel };
        okButton.Click += (_, _) => ApplySelection();
        var buttons = Dialogs.CreateButtonRow(okButton, cancelButton);
        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8);

        Controls.Add(layout);
        Controls.Add(buttons);
        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    /// <summary>Вибрати технологію перемикачем (для демонстрації).</summary>
    public void Select(AccessControlTechnology technology) => _radios[technology].Checked = true;

    /// <summary>Застосовує вибір через монітор звернень.</summary>
    public void ApplySelection()
    {
        var selected = _radios.First(r => r.Value.Checked).Key;
        if (selected == _access.Technology)
        {
            DialogResult = DialogResult.OK;
            return;
        }

        var result = _access.SetTechnology(_actor, selected);
        if (!result.Success)
        {
            Dialogs.Error(this, result.Message);
            return;
        }

        Dialogs.Info(this, result.Message + "\n\n" + selected.Description());
        DialogResult = DialogResult.OK;
    }
}
