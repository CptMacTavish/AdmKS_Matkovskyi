// ============================================================================
// Файл: Models/SecurityLevel.cs
// Призначення: РІВНІ СЕКРЕТНОСТІ мандатної моделі (лабораторна робота №2).
//
//   • SecurityLevel — упорядкований перелік рівнів (від найнижчого до найвищого):
//       Не таємно < Таємно < Цілком таємно < Особливої важливості;
//     той самий перелік використовується і як РІВЕНЬ ДОСТУПУ користувача
//     (суб'єкта), і як МІТКА КОНФІДЕНЦІЙНОСТІ файлу (об'єкта);
//   • ToDisplayName() — назва рівня українською для показу у вікнах;
//   • SecurityLevels.All — усі рівні по порядку (для списків вибору).
// Числові значення enum задають порядок: чим більше число, тим вищий рівень.
// ============================================================================

namespace AdmKS.Models;

/// <summary>
/// Рівень секретності. Рівні утворюють упорядковану множину (ієрархію),
/// тому їх можна порівнювати звичайними операторами &lt;, &gt;=.
/// </summary>
public enum SecurityLevel
{
    /// <summary>Не таємно — найнижчий рівень (загальнодоступна інформація).</summary>
    Unclassified = 0,

    /// <summary>Таємно.</summary>
    Secret = 1,

    /// <summary>Цілком таємно.</summary>
    TopSecret = 2,

    /// <summary>Особливої важливості — найвищий рівень.</summary>
    SpecialImportance = 3,
}

/// <summary>Допоміжні функції для рівнів секретності.</summary>
public static class SecurityLevels
{
    /// <summary>Усі рівні від найнижчого до найвищого.</summary>
    public static IReadOnlyList<SecurityLevel> All { get; } =
        [SecurityLevel.Unclassified, SecurityLevel.Secret, SecurityLevel.TopSecret, SecurityLevel.SpecialImportance];

    /// <summary>Назва рівня українською.</summary>
    public static string ToDisplayName(this SecurityLevel level) => level switch
    {
        SecurityLevel.Unclassified => "Не таємно",
        SecurityLevel.Secret => "Таємно",
        SecurityLevel.TopSecret => "Цілком таємно",
        SecurityLevel.SpecialImportance => "Особливої важливості",
        _ => level.ToString(),
    };

    /// <summary>
    /// Назва для рівня, який може бути ще не призначений (null).
    /// Непризначена мітка показується явно, щоб адміністратор її помітив.
    /// </summary>
    public static string ToDisplayName(this SecurityLevel? level) =>
        level is { } value ? value.ToDisplayName() : "— не призначено —";

    /// <summary>Номер рівня для показу в таблицях (0 … 3).</summary>
    public static int Rank(this SecurityLevel level) => (int)level;
}
