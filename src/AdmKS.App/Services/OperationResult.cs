// ============================================================================
// Файл: Services/OperationResult.cs
// Призначення: ТИПИ РЕЗУЛЬТАТІВ, які повертає UserService.
//
//   • OperationResult      — «успіх / помилка» + повідомлення для користувача;
//   • AuthenticationStatus — можливі результати входу: успіх, немає користувача,
//                            пароль ще не задано, невірний пароль;
//   • AuthenticationResult — статус входу + користувач, який увійшов.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Services;

/// <summary>Результат операції сервісу: успіх/помилка та повідомлення для користувача.</summary>
public sealed record OperationResult(bool Success, string Message)
{
    public static OperationResult Ok(string message) => new(true, message);
    public static OperationResult Fail(string message) => new(false, message);
}

public enum AuthenticationStatus
{
    Success,
    UserNotFound,
    /// <summary>Користувач існує, але пароль ще не задано (перший вхід).</summary>
    PasswordNotSet,
    InvalidPassword,
}

public sealed record AuthenticationResult(AuthenticationStatus Status, User? User);
