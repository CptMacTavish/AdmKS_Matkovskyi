// ============================================================================
// Файл: UI/Auth/LoginForm.cs
// Призначення: ВІКНО ВХОДУ (автентифікація).
//
//   • поля «Ім'я користувача» та «Пароль»;
//   • після 3 невдалих спроб доступ блокується;
//   • якщо пароль ще не задано (перший вхід) — пропонує його створити.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>
/// Вікно автентифікації. Без успішного входу доступ до застосунку не надається.
/// </summary>
public sealed class LoginForm : Form
{
    /// <summary>Кількість невдалих спроб, після якої вікно закривається.</summary>
    public const int MaxFailedAttempts = 3;

    private readonly UserService _userService;
    private readonly TextBox _userNameBox = new() { Width = 260 };
    private readonly TextBox _passwordBox = new() { Width = 260, UseSystemPasswordChar = true };
    private int _failedAttempts;

    public LoginForm(UserService userService)
    {
        _userService = userService;

        var layout = Dialogs.CreateFormLayout();
        Dialogs.AddRow(layout, "Ім'я користувача:", _userNameBox);
        Dialogs.AddRow(layout, "Пароль:", _passwordBox);

        var loginButton = new Button { Text = "Увійти" };
        var cancelButton = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel };
        loginButton.Click += (_, _) => TryLogin();

        var buttons = Dialogs.CreateButtonRow(loginButton, cancelButton);
        layout.Controls.Add(buttons);
        layout.SetColumnSpan(buttons, 2);

        Dialogs.ConfigureDialog(this, $"Автентифікація — {AppInfo.WindowTitle}", layout);
        AcceptButton = loginButton;
        CancelButton = cancelButton;
    }

    /// <summary>Користувач, який успішно пройшов автентифікацію (null — вхід не виконано).</summary>
    public User? AuthenticatedUser { get; private set; }

    /// <summary>true — вікно закрито через перевищення кількості спроб.</summary>
    public bool AttemptsExhausted => _failedAttempts >= MaxFailedAttempts;

    private void TryLogin()
    {
        string userName = _userNameBox.Text.Trim();
        if (userName.Length == 0)
        {
            Dialogs.Error(this, "Введіть ім'я користувача.");
            _userNameBox.Focus();
            return;
        }

        var result = _userService.Authenticate(userName, _passwordBox.Text);

        switch (result.Status)
        {
            case AuthenticationStatus.Success:
                Complete(result.User!);
                break;

            case AuthenticationStatus.PasswordNotSet:
                // Перший вхід: користувач є в базі, але пароль ще не створено.
                OfferInitialPassword(result.User!);
                break;

            default:
                // Для «немає користувача» і «невірний пароль» — однакове повідомлення,
                // щоб не підказувати зловмиснику, які імена існують у системі.
                RegisterFailedAttempt();
                break;
        }
    }

    private void OfferInitialPassword(User user)
    {
        if (!Dialogs.Confirm(this, $"Для користувача «{user.UserName}» пароль ще не задано.\nСтворити пароль зараз?"))
            return;

        // Перший пароль користувач створює сам для себе і сам обирає його тип.
        using var passwordForm = new PasswordForm(_userService, user, user, PasswordFormMode.Create);
        if (passwordForm.ShowDialog(this) == DialogResult.OK)
            Complete(user);
    }

    private void RegisterFailedAttempt()
    {
        _failedAttempts++;
        _passwordBox.Clear();

        if (AttemptsExhausted)
        {
            Dialogs.Error(this, $"Перевищено кількість спроб входу ({MaxFailedAttempts}). Доступ заблоковано.");
            DialogResult = DialogResult.Abort;
            return;
        }

        Dialogs.Error(this, $"Невірне ім'я користувача або пароль.\nЗалишилось спроб: {MaxFailedAttempts - _failedAttempts}.");
        _passwordBox.Focus();
    }

    private void Complete(User user)
    {
        AuthenticatedUser = user;
        DialogResult = DialogResult.OK; // закриває модальне вікно
    }
}
