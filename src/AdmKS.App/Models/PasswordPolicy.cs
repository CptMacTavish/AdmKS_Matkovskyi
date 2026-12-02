// ============================================================================
// Файл: Models/PasswordPolicy.cs
// Призначення: ТИПИ ПАРОЛЮ — «Простий» і «Складний».
//
//   • PasswordPolicy — перелік (enum) двох варіантів;
//   • ToDisplayName() — назва типу українською для показу у вікнах.
// Самі правила (довжина, набори символів) — у Security/PasswordValidator.cs.
// ============================================================================

namespace AdmKS.Models;

/// <summary>
/// Налаштування складності паролю, яке обирається під час створення/зміни паролю.
/// </summary>
public enum PasswordPolicy
{
    /// <summary>Простий пароль: будь-яка довжина, будь-які символи.</summary>
    Simple,

    /// <summary>Складний пароль: не менше 8 символів і щонайменше 3 набори символів.</summary>
    Complex,
}

public static class PasswordPolicyExtensions
{
    public static string ToDisplayName(this PasswordPolicy policy) => policy switch
    {
        PasswordPolicy.Simple => "Простий",
        PasswordPolicy.Complex => "Складний",
        _ => policy.ToString(),
    };
}
