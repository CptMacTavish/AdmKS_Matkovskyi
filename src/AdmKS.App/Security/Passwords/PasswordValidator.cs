// ============================================================================
// Файл: Security/Passwords/PasswordValidator.cs
// Призначення: ПЕРЕВІРКА ПАРОЛЮ на відповідність обраному типу.
//
//   • Простий  — будь-яка довжина (але не порожній) і будь-які символи;
//   • Складний — не менше 8 символів і символи щонайменше з 3 наборів.
// Повертає: чи пароль правильний, список порушень і які набори використано.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Security;

/// <summary>Результат перевірки паролю на відповідність обраному типу.</summary>
public sealed record PasswordValidationResult(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyCollection<CharacterSetKind> UsedSets);

/// <summary>
/// Перевірка паролю на дотримання вимог:
///  • простий  — будь-яка довжина і будь-які символи;
///  • складний — довжина ≥ 8 і символи щонайменше з 3 наборів.
/// </summary>
public static class PasswordValidator
{
    public const int ComplexMinLength = 8;
    public const int ComplexMinCharacterSets = 3;

    /// <summary>Повертає набори символів, які використано в паролі (у порядку enum).</summary>
    public static IReadOnlyCollection<CharacterSetKind> DetectCharacterSets(string password)
    {
        var used = new SortedSet<CharacterSetKind>();
        foreach (char c in password)
        {
            if (CharacterSets.Classify(c) is { } set)
                used.Add(set.Kind);
        }
        return used;
    }

    public static PasswordValidationResult Validate(string? password, PasswordPolicy policy)
    {
        password ??= string.Empty;
        var errors = new List<string>();
        var usedSets = DetectCharacterSets(password);

        // Порожній рядок у базі означає «пароль не задано», тому навіть
        // простий пароль має містити хоча б один символ.
        if (password.Length == 0)
            errors.Add("Пароль не може бути порожнім.");

        if (policy == PasswordPolicy.Complex)
        {
            if (password.Length < ComplexMinLength)
                errors.Add($"Довжина складного паролю має бути не менше {ComplexMinLength} символів (зараз {password.Length}).");

            if (usedSets.Count < ComplexMinCharacterSets)
                errors.Add($"Складний пароль має містити символи щонайменше {ComplexMinCharacterSets} наборів (зараз {usedSets.Count}).");
        }

        return new PasswordValidationResult(errors.Count == 0, errors, usedSets);
    }
}
