// ============================================================================
// Файл: Models/User.cs
// Призначення: ОПИС КОРИСТУВАЧА — які поля має один запис у базі даних.
//
//   • User — ім'я, пароль (у вигляді хешу), тип паролю, ознака адміністратора,
//     рівень доступу мандатної моделі (Лаб. №2), дата створення,
//     дата останньої зміни паролю;
//   • StoredPassword — як саме зберігається пароль: алгоритм, кількість
//     ітерацій, сіль і хеш. Відкритий пароль не зберігається ніде.
// ============================================================================

using System.Text.Json.Serialization;

namespace AdmKS.Models;

/// <summary>
/// Запис користувача в базі даних.
/// </summary>
public sealed class User
{
    public string UserName { get; set; } = string.Empty;

    /// <summary>
    /// Хеш паролю. Сам пароль ніколи не зберігається у відкритому вигляді.
    /// null — пароль ще не задано (користувач створений, але не активований).
    /// </summary>
    public StoredPassword? Password { get; set; }

    /// <summary>Тип паролю (простий/складний), обраний під час його останнього встановлення.</summary>
    public PasswordPolicy PasswordPolicy { get; set; } = PasswordPolicy.Simple;

    /// <summary>
    /// true — користувач входить до пулу адміністраторів.
    /// У базах зі старої версії поля немає, тоді воно читається як false.
    /// </summary>
    public bool IsAdmin { get; set; }

    /// <summary>
    /// [Лаб. №2] Рівень доступу користувача в мандатній моделі (Не таємно … Особливої важливості).
    /// null — рівень ще не призначено: такий користувач не має доступу до жодного ресурсу,
    /// доки адміністратор не призначить йому рівень.
    /// </summary>
    public SecurityLevel? Clearance { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? PasswordChangedAt { get; set; }

    [JsonIgnore]
    public bool HasPassword => Password is not null;

    /// <summary>Назва ролі українською для показу у вікнах.</summary>
    [JsonIgnore]
    public string RoleName => IsAdmin ? "Адміністратор" : "Користувач";
}

/// <summary>
/// Збережений пароль: алгоритм, кількість ітерацій, сіль і хеш (Base64).
/// Зберігання алгоритму та ітерацій дозволяє згодом посилити хешування,
/// не ламаючи вже створені записи.
/// </summary>
public sealed record StoredPassword(string Algorithm, int Iterations, string Salt, string Hash);
