// ============================================================================
// Файл: UI/Auth/PasswordForm.cs
// Призначення: ВІКНО СТВОРЕННЯ / ЗМІНИ ПАРОЛЮ.
//
//   • три режими: створення паролю, зміна паролю (з поточним паролем),
//     зміна паролю адміністратором (без поточного паролю);
//   • перемикач «Простий / Складний»: вільний при створенні паролю,
//     при зміні — доступний лише адміністратору;
//   • підказка в реальному часі: довжина, використані набори символів,
//     відповідає пароль вимогам чи ні.
// ============================================================================

using AdmKS.Models;
using AdmKS.Security;
using AdmKS.Services;

namespace AdmKS.UI;

public enum PasswordFormMode
{
    /// <summary>Створення (введення) паролю для користувача без паролю. Тип обирає сам користувач.</summary>
    Create,

    /// <summary>Зміна існуючого паролю (потрібен поточний пароль). Тип змінює лише адміністратор.</summary>
    Change,

    /// <summary>Адміністратор змінює пароль іншому користувачу: поточний пароль не потрібен.</summary>
    AdminReset,
}

/// <summary>
/// Вікно створення/зміни паролю з вибором типу (простий/складний)
/// і живою підказкою, чи відповідає пароль вимогам.
/// </summary>
public sealed class PasswordForm : Form
{
    private readonly UserService _userService;
    private readonly User _actor;      // хто виконує дію (користувач, який увійшов)
    private readonly User _user;       // чий пароль створюється / змінюється
    private readonly PasswordFormMode _mode;

    private readonly TextBox _currentPasswordBox = NewPasswordBox();
    private readonly TextBox _newPasswordBox = NewPasswordBox();
    private readonly TextBox _confirmPasswordBox = NewPasswordBox();
    private readonly RadioButton _simpleRadio = new() { Text = PasswordPolicy.Simple.ToDisplayName(), AutoSize = true };
    private readonly RadioButton _complexRadio = new() { Text = PasswordPolicy.Complex.ToDisplayName(), AutoSize = true };
    private readonly CheckBox _showPasswordsCheck = new() { Text = "Показати паролі", AutoSize = true };
    private readonly Label _analysisLabel = new() { AutoSize = true, MaximumSize = new Size(420, 0) };

    /// <param name="actor">Користувач, який увійшов у програму і виконує дію.</param>
    /// <param name="user">Користувач, чий пароль створюється або змінюється.</param>
    public PasswordForm(UserService userService, User actor, User user, PasswordFormMode mode)
    {
        _userService = userService;
        _actor = actor;
        _user = user;
        _mode = mode;

        var layout = Dialogs.CreateFormLayout();

        Dialogs.AddRow(layout, "Користувач:", new Label
        {
            Text = user.UserName,
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(3, 6, 3, 3),
        });

        if (mode == PasswordFormMode.Change)
            Dialogs.AddRow(layout, "Поточний пароль:", _currentPasswordBox);

        // Хто може обирати тип паролю:
        //   • створення паролю — сам користувач;
        //   • зміна паролю — лише адміністратор (звичайний користувач зберігає поточний тип).
        bool canChoosePolicy = mode != PasswordFormMode.Change || _userService.IsAdmin(actor.UserName);

        var policyPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        policyPanel.Controls.AddRange(new Control[] { _simpleRadio, _complexRadio });
        if (!canChoosePolicy)
        {
            _simpleRadio.Enabled = false;
            _complexRadio.Enabled = false;
            policyPanel.Controls.Add(new Label
            {
                Text = "(змінює лише адміністратор)",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 5, 3, 3),
            });
        }
        Dialogs.AddRow(layout, "Тип паролю:", policyPanel);

        Dialogs.AddRow(layout, "Новий пароль:", _newPasswordBox);
        Dialogs.AddRow(layout, "Підтвердження:", _confirmPasswordBox);

        layout.Controls.Add(new Label());          // порожня клітинка під підписами
        layout.Controls.Add(_showPasswordsCheck);

        string adminNote = mode == PasswordFormMode.AdminReset
            ? $"\nРежим адміністратора ({actor.UserName}): поточний пароль користувача не потрібен."
            : "";

        var hint = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(420, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(3, 10, 3, 3),
            Text = "Простий — будь-яка довжина і будь-які символи.\n" +
                   $"Складний — не менше {PasswordValidator.ComplexMinLength} символів і щонайменше " +
                   $"{PasswordValidator.ComplexMinCharacterSets} з 4 наборів: цифри, латинські літери, " +
                   "українські літери, спецсимволи." + adminNote,
        };
        AddFullWidth(layout, hint);
        AddFullWidth(layout, _analysisLabel);

        var okButton = new Button { Text = "Зберегти" };
        var cancelButton = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel };
        okButton.Click += (_, _) => Save();
        AddFullWidth(layout, Dialogs.CreateButtonRow(okButton, cancelButton));

        string title = mode switch
        {
            PasswordFormMode.Create => "Створення паролю",
            PasswordFormMode.Change => "Зміна паролю",
            _ => "Зміна паролю користувача (адміністратор)",
        };
        Dialogs.ConfigureDialog(this, title, layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;

        // За замовчуванням — тип, з яким пароль було задано востаннє.
        (user.PasswordPolicy == PasswordPolicy.Complex ? _complexRadio : _simpleRadio).Checked = true;

        // Перерахунок підказки при будь-якій зміні паролю або типу.
        _newPasswordBox.TextChanged += (_, _) => UpdateAnalysis();
        _simpleRadio.CheckedChanged += (_, _) => UpdateAnalysis();
        _showPasswordsCheck.CheckedChanged += (_, _) => TogglePasswordVisibility();
        UpdateAnalysis();
    }

    private PasswordPolicy SelectedPolicy => _complexRadio.Checked ? PasswordPolicy.Complex : PasswordPolicy.Simple;

    private static TextBox NewPasswordBox() => new() { Width = 260, UseSystemPasswordChar = true };

    private static void AddFullWidth(TableLayoutPanel layout, Control control)
    {
        layout.Controls.Add(control);
        layout.SetColumnSpan(control, 2);
    }

    private void TogglePasswordVisibility()
    {
        bool hide = !_showPasswordsCheck.Checked;
        _currentPasswordBox.UseSystemPasswordChar = hide;
        _newPasswordBox.UseSystemPasswordChar = hide;
        _confirmPasswordBox.UseSystemPasswordChar = hide;
    }

    /// <summary>
    /// Показує довжину паролю, використані набори символів і результат перевірки.
    /// Це лише підказка — остаточна перевірка виконується в UserService.
    /// </summary>
    private void UpdateAnalysis()
    {
        string password = _newPasswordBox.Text;
        var result = PasswordValidator.Validate(password, SelectedPolicy);

        string sets = result.UsedSets.Count == 0
            ? "—"
            : string.Join(", ", result.UsedSets.Select(k => CharacterSets.Get(k).ShortName));

        string status = result.IsValid
            ? "✔ Пароль відповідає вимогам."
            : "✖ " + string.Join("\n✖ ", result.Errors);

        _analysisLabel.Text = $"Довжина: {password.Length}.  Набори символів ({result.UsedSets.Count}): {sets}\n{status}";
        _analysisLabel.ForeColor = result.IsValid ? Color.ForestGreen : Color.Firebrick;
    }

    private void Save()
    {
        if (_newPasswordBox.Text != _confirmPasswordBox.Text)
        {
            Dialogs.Error(this, "Новий пароль і підтвердження не збігаються.");
            _confirmPasswordBox.Focus();
            return;
        }

        // Права і вимоги до паролю ще раз перевіряє сервіс — вікно лише передає дані.
        var result = _mode switch
        {
            PasswordFormMode.Create =>
                _userService.SetInitialPassword(_user.UserName, _newPasswordBox.Text, SelectedPolicy),
            PasswordFormMode.Change =>
                _userService.ChangePassword(_actor.UserName, _user.UserName, _currentPasswordBox.Text,
                                            _newPasswordBox.Text, SelectedPolicy),
            _ =>
                _userService.ResetPasswordByAdmin(_actor.UserName, _user.UserName, _newPasswordBox.Text, SelectedPolicy),
        };

        if (!result.Success)
        {
            Dialogs.Error(this, result.Message);
            return;
        }

        Dialogs.Info(this, result.Message);
        DialogResult = DialogResult.OK;
    }
}
