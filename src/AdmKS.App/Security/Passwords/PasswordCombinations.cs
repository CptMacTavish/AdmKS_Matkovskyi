// ============================================================================
// Файл: Security/Passwords/PasswordCombinations.cs
// Призначення: МАТЕМАТИКА ДЛЯ ЗАВДАННЯ 1 (дослідження кількості паролів).
//
//   • Count()             — N = A^L (A — кількість символів, L — довжина);
//   • CountUsingEachSet() — кількість паролів, де КОЖЕН набір використано хоча б раз;
//   • EntropyBits()       — ентропія H = L·log2(A), біт;
//   • BruteForceSeconds() — час повного перебору при заданій швидкості;
//   • Format...()         — гарний вигляд великих чисел і тривалості.
// ============================================================================

using System.Globalization;
using System.Numerics;

namespace AdmKS.Security;

/// <summary>
/// Обчислення кількості можливих паролів (завдання 1 лабораторної роботи).
///
///   N = A^L,
/// де A — потужність алфавіту (сума потужностей обраних наборів символів),
///    L — довжина паролю.
///
/// Значення швидко перевищують межі long, тому використовується BigInteger.
/// </summary>
public static class PasswordCombinations
{
    /// <summary>Кількість паролів довжини L з алфавіту потужністю A: N = A^L.</summary>
    public static BigInteger Count(int alphabetSize, int length) =>
        BigInteger.Pow(alphabetSize, length);

    /// <summary>
    /// Кількість паролів довжини L, у яких КОЖЕН з обраних наборів
    /// використано хоча б один раз (формула включень-виключень):
    ///   N = Σ по підмножинах S ⊆ K  (-1)^(|K|-|S|) · (Σ_{i∈S} A_i)^L.
    /// Це точніша оцінка для правила «пароль містить символи k наборів».
    /// </summary>
    public static BigInteger CountUsingEachSet(IReadOnlyList<int> setSizes, int length)
    {
        int k = setSizes.Count;
        BigInteger total = BigInteger.Zero;

        for (int mask = 1; mask < (1 << k); mask++)
        {
            int alphabet = 0, setsInMask = 0;
            for (int i = 0; i < k; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                alphabet += setSizes[i];
                setsInMask++;
            }

            BigInteger term = BigInteger.Pow(alphabet, length);
            total += (k - setsInMask) % 2 == 0 ? term : -term;
        }
        return total;
    }

    /// <summary>Ентропія паролю в бітах: H = L · log2(A).</summary>
    public static double EntropyBits(int alphabetSize, int length) =>
        alphabetSize <= 1 ? 0 : length * Math.Log2(alphabetSize);

    /// <summary>
    /// Час повного перебору (с) при заданій швидкості (паролів/с).
    /// Обчислюється через логарифми, щоб не переповнити double.
    /// </summary>
    public static double BruteForceSeconds(BigInteger combinations, double guessesPerSecond) =>
        combinations.IsZero ? 0 : Math.Exp(BigInteger.Log(combinations) - Math.Log(guessesPerSecond));

    /// <summary>Велике число: до 10^15 — повністю, далі — у вигляді m·10^e.</summary>
    public static string Format(BigInteger value)
    {
        if (value < BigInteger.Pow(10, 15))
            return value.ToString("N0", CultureInfo.CurrentCulture);

        return FormatScientific(BigInteger.Log10(value));
    }

    public static string FormatDuration(double seconds)
    {
        const double minute = 60, hour = 3600, day = 86_400, year = 365.25 * day;

        if (double.IsInfinity(seconds)) return "∞";
        if (seconds < 1) return "< 1 с";
        if (seconds < minute) return $"{seconds:F0} с";
        if (seconds < hour) return $"{seconds / minute:F1} хв";
        if (seconds < day) return $"{seconds / hour:F1} год";
        if (seconds < year) return $"{seconds / day:F1} дн.";

        // Скорочення «р.» не залежить від числа (на відміну від «рік/роки/років»).
        double years = seconds / year;
        return years < 1e6 ? $"{years:N0} р." : $"{FormatScientific(Math.Log10(years))} р.";
    }

    /// <summary>Форматує число, задане десятковим логарифмом, як «m·10^e».</summary>
    private static string FormatScientific(double log10)
    {
        int exponent = (int)Math.Floor(log10);
        double mantissa = Math.Pow(10, log10 - exponent);

        // Захист від похибки округлення (наприклад, 9.999 → 10.00).
        if (mantissa >= 9.995)
        {
            mantissa /= 10;
            exponent++;
        }
        return $"{mantissa:F2}·10^{exponent}";
    }
}
