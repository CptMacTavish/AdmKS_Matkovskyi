// ============================================================================
// Файл: Security/Passwords/CharacterSets.cs
// Призначення: ЧОТИРИ НАБОРИ СИМВОЛІВ, які розглядає лабораторна робота.
//
//   • цифри (10), латинські літери (26 / 52 з урахуванням регістру),
//     українські літери (33 / 66), спецсимволи (32);
//   • Classify() — визначає, до якого набору належить символ.
// Цей файл — єдине джерело даних про набори: ним користуються і перевірка
// паролів, і калькулятор комбінацій.
// ============================================================================

namespace AdmKS.Security;

/// <summary>Чотири набори символів, які розглядаються в лабораторній роботі.</summary>
public enum CharacterSetKind
{
    Digits,
    Latin,
    Ukrainian,
    Special,
}

/// <summary>
/// Набір символів. Для літер <see cref="Alphabet"/> містить лише малі літери,
/// а великі враховуються через <see cref="HasLetterCase"/>.
/// </summary>
public sealed record CharacterSet(CharacterSetKind Kind, string Name, string ShortName, string Alphabet, bool HasLetterCase)
{
    /// <summary>
    /// Потужність набору. Якщо враховується регістр, кількість літер подвоюється
    /// (наприклад, латиниця: 26 → 52).
    /// </summary>
    public int GetSize(bool caseSensitive) =>
        Alphabet.Length * (HasLetterCase && caseSensitive ? 2 : 1);

    public bool Contains(char c) =>
        Alphabet.Contains(HasLetterCase ? char.ToLowerInvariant(c) : c);
}

/// <summary>
/// Єдине джерело правди про набори символів: використовується і перевіркою
/// паролів, і калькулятором кількості комбінацій.
/// </summary>
public static class CharacterSets
{
    public static readonly CharacterSet Digits = new(
        CharacterSetKind.Digits, "Цифри", "цифри", "0123456789", HasLetterCase: false);

    public static readonly CharacterSet Latin = new(
        CharacterSetKind.Latin, "Латинські літери", "латиниця", "abcdefghijklmnopqrstuvwxyz", HasLetterCase: true);

    // 33 літери українського алфавіту (включно з ґ, є, і, ї).
    public static readonly CharacterSet Ukrainian = new(
        CharacterSetKind.Ukrainian, "Українські літери", "кирилиця", "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя", HasLetterCase: true);

    // 32 друковані спецсимволи ASCII (пробіл не враховується).
    public static readonly CharacterSet Special = new(
        CharacterSetKind.Special, "Спецсимволи", "спецсимволи", "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~", HasLetterCase: false);

    public static IReadOnlyList<CharacterSet> All { get; } = [Digits, Latin, Ukrainian, Special];

    public static CharacterSet Get(CharacterSetKind kind) => All.First(s => s.Kind == kind);

    /// <summary>
    /// Визначає, до якого набору належить символ.
    /// null — символ не входить до жодного з чотирьох наборів (пробіл, ы, ё тощо).
    /// </summary>
    public static CharacterSet? Classify(char c) => All.FirstOrDefault(s => s.Contains(c));
}
