// ============================================================================
// Файл: Security/Passwords/PasswordHasher.cs
// Призначення: ХЕШУВАННЯ ПАРОЛІВ (безпечне зберігання).
//
//   • Hash()   — перетворює пароль на «відбиток» (хеш) алгоритмом PBKDF2-SHA256
//                з випадковою сіллю; з хешу пароль відновити неможливо;
//   • Verify() — при вході обчислює хеш введеного паролю і порівнює зі
//                збереженим.
// ============================================================================

using System.Security.Cryptography;
using AdmKS.Models;

namespace AdmKS.Security;

/// <summary>
/// Хешування паролів за алгоритмом PBKDF2-HMAC-SHA256 з випадковою сіллю.
/// Сіль унеможливлює використання заздалегідь обчислених таблиць (rainbow tables),
/// а велика кількість ітерацій уповільнює перебір паролів.
/// </summary>
public static class PasswordHasher
{
    private const string Algorithm = "PBKDF2-SHA256";
    private const int SaltSize = 16;      // байт
    private const int HashSize = 32;      // байт
    private const int Iterations = 100_000;

    public static StoredPassword Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

        return new StoredPassword(Algorithm, Iterations, Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    public static bool Verify(string password, StoredPassword stored)
    {
        if (stored.Algorithm != Algorithm)
            return false;

        byte[] salt = Convert.FromBase64String(stored.Salt);
        byte[] expected = Convert.FromBase64String(stored.Hash);
        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, stored.Iterations, HashAlgorithmName.SHA256, expected.Length);

        // Порівняння за сталий час: тривалість не залежить від того,
        // на якому байті хеші розходяться (захист від атак за часом).
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
