// ============================================================================
// Файл: Services/Users/UserService.cs
// Призначення: ГОЛОВНА ЛОГІКА РОБОТИ З КОРИСТУВАЧАМИ («двигун» програми).
//
//   • EnsureInitialUsers()    — створення 5 початкових користувачів;
//   • EnsureInitialAdmin()    — призначення першого адміністратора;
//   • AddUser()               — додавання нового користувача;
//   • SetInitialPassword()    — створення паролю (тип обирає сам користувач);
//   • ChangePassword()        — зміна паролю (потрібен поточний пароль;
//                               змінити тип паролю може лише адміністратор);
//   • ResetPasswordByAdmin()  — адміністратор змінює пароль будь-якому користувачу;
//   • SetAdministrator()      — надання / відкликання прав адміністратора;
//   • Authenticate()          — автентифікація (перевірка імені та паролю).
// Усі перевірки (вимоги до паролю, права адміністратора) виконуються тут,
// а не у вікнах, тому їх неможливо обійти через інтерфейс.
// ============================================================================

using System.Text.RegularExpressions;
using AdmKS.Models;
using AdmKS.Security;
using AdmKS.Storage;

namespace AdmKS.Services;

/// <summary>
/// Бізнес-логіка роботи з користувачами: додавання, створення та зміна паролів,
/// автентифікація. Усі перевірки виконуються тут, а не у формах, тому вимоги
/// до паролів неможливо обійти через інтерфейс.
/// </summary>
public sealed class UserService
{
    // Ім'я: літери (будь-якого алфавіту), цифри, «_», «-», «.»; довжина 3–32.
    private static readonly Regex UserNameRegex = new(@"^[\p{L}\d_.\-]{3,32}$", RegexOptions.Compiled);

    private readonly IUserRepository _repository;

    public UserService(IUserRepository repository) => _repository = repository;

    public string DatabaseLocation => _repository.Location;

    public IReadOnlyList<User> GetUsers() => _repository.GetAll();

    public User? FindUser(string userName) => _repository.Find(userName.Trim());

    /// <summary>
    /// Чи входить користувач до пулу адміністраторів. Права завжди перевіряються
    /// за актуальним записом у базі, а не за копією, яку тримає вікно.
    /// </summary>
    public bool IsAdmin(string userName) => _repository.Find(userName.Trim())?.IsAdmin == true;

    /// <summary>
    /// Створює початкових користувачів Prefix_1 … Prefix_N, яких ще немає в базі.
    /// Повторний виклик нічого не дублює.
    /// </summary>
    public void EnsureInitialUsers(string prefix, int count)
    {
        for (int i = 1; i <= count; i++)
        {
            string userName = $"{prefix}_{i}";
            if (_repository.Find(userName) is null)
                _repository.Add(new User { UserName = userName, CreatedAt = DateTime.Now });
        }
    }

    /// <summary>
    /// Якщо в базі немає жодного адміністратора (перший запуск або база зі старої
    /// версії програми) — робить адміністратором вказаного користувача.
    /// Якщо адміністратори вже є, нічого не змінює.
    /// </summary>
    public void EnsureInitialAdmin(string userName)
    {
        if (_repository.GetAll().Any(u => u.IsAdmin))
            return;

        var user = _repository.Find(userName);
        if (user is null)
            return;

        user.IsAdmin = true;
        _repository.Update(user);
    }

    /// <summary>
    /// Надає (isAdmin = true) або відкликає (false) права адміністратора.
    /// Виконати може лише адміністратор. Останнього адміністратора позбавити прав
    /// не можна — інакше керувати системою стане нікому.
    /// </summary>
    public OperationResult SetAdministrator(string actorUserName, string userName, bool isAdmin)
    {
        if (!IsAdmin(actorUserName))
            return OperationResult.Fail("Цю дію може виконати лише адміністратор.");

        var user = _repository.Find(userName);
        if (user is null)
            return OperationResult.Fail($"Користувача «{userName}» не знайдено.");

        if (user.IsAdmin == isAdmin)
            return OperationResult.Fail(isAdmin
                ? $"Користувач «{user.UserName}» вже є адміністратором."
                : $"Користувач «{user.UserName}» не є адміністратором.");

        if (!isAdmin && _repository.GetAll().Count(u => u.IsAdmin) == 1)
            return OperationResult.Fail("Неможливо забрати права в останнього адміністратора: у системі має залишитися хоча б один.");

        user.IsAdmin = isAdmin;
        _repository.Update(user);

        return OperationResult.Ok(isAdmin
            ? $"Користувачу «{user.UserName}» надано права адміністратора."
            : $"У користувача «{user.UserName}» відкликано права адміністратора.");
    }

    /// <summary>Додає нового користувача без паролю (пароль задається окремо).</summary>
    public OperationResult AddUser(string userName)
    {
        userName = userName.Trim();

        if (!UserNameRegex.IsMatch(userName))
            return OperationResult.Fail("Ім'я користувача має містити 3–32 символи: літери, цифри, «_», «-» або «.».");

        if (_repository.Find(userName) is not null)
            return OperationResult.Fail($"Користувач «{userName}» вже існує.");

        _repository.Add(new User { UserName = userName, CreatedAt = DateTime.Now });
        return OperationResult.Ok($"Користувача «{userName}» додано до бази даних.");
    }

    /// <summary>
    /// Створення (введення) паролю для користувача, у якого пароль ще не задано.
    /// Тип паролю (простий/складний) користувач обирає самостійно.
    /// </summary>
    public OperationResult SetInitialPassword(string userName, string newPassword, PasswordPolicy policy)
    {
        var user = _repository.Find(userName);
        if (user is null)
            return OperationResult.Fail($"Користувача «{userName}» не знайдено.");

        if (user.HasPassword)
            return OperationResult.Fail("Пароль уже задано. Для зміни потрібно вказати поточний пароль.");

        return ApplyPassword(user, newPassword, policy);
    }

    /// <summary>
    /// Зміна паролю з підтвердженням поточним паролем.
    /// actorUserName — хто виконує зміну (користувач, який увійшов у програму).
    /// Тип паролю може змінити лише адміністратор; звичайний користувач
    /// змінює пароль, зберігаючи його поточний тип.
    /// </summary>
    public OperationResult ChangePassword(string actorUserName, string userName,
                                          string currentPassword, string newPassword, PasswordPolicy policy)
    {
        var user = _repository.Find(userName);
        if (user?.Password is null)
            return OperationResult.Fail($"Користувача «{userName}» не знайдено або пароль ще не задано.");

        if (policy != user.PasswordPolicy && !IsAdmin(actorUserName))
            return OperationResult.Fail("Змінити тип паролю (простий / складний) може лише адміністратор.");

        if (!PasswordHasher.Verify(currentPassword, user.Password))
            return OperationResult.Fail("Поточний пароль введено невірно.");

        if (PasswordHasher.Verify(newPassword, user.Password))
            return OperationResult.Fail("Новий пароль має відрізнятися від поточного.");

        return ApplyPassword(user, newPassword, policy);
    }

    /// <summary>
    /// Адміністратор змінює пароль будь-якому користувачу без знання поточного паролю
    /// і може змінити тип паролю. Вимоги до обраного типу перевіряються як завжди.
    /// </summary>
    public OperationResult ResetPasswordByAdmin(string actorUserName, string userName,
                                                string newPassword, PasswordPolicy policy)
    {
        if (!IsAdmin(actorUserName))
            return OperationResult.Fail("Змінювати паролі інших користувачів може лише адміністратор.");

        var user = _repository.Find(userName);
        if (user is null)
            return OperationResult.Fail($"Користувача «{userName}» не знайдено.");

        return ApplyPassword(user, newPassword, policy);
    }

    public AuthenticationResult Authenticate(string userName, string password)
    {
        var user = _repository.Find(userName.Trim());

        if (user is null)
            return new AuthenticationResult(AuthenticationStatus.UserNotFound, null);

        if (user.Password is null)
            return new AuthenticationResult(AuthenticationStatus.PasswordNotSet, user);

        return PasswordHasher.Verify(password, user.Password)
            ? new AuthenticationResult(AuthenticationStatus.Success, user)
            : new AuthenticationResult(AuthenticationStatus.InvalidPassword, null);
    }

    /// <summary>Спільна частина створення/зміни: перевірка вимог, хешування, збереження.</summary>
    private OperationResult ApplyPassword(User user, string newPassword, PasswordPolicy policy)
    {
        var validation = PasswordValidator.Validate(newPassword, policy);
        if (!validation.IsValid)
        {
            return OperationResult.Fail(
                $"Пароль не відповідає вимогам ({policy.ToDisplayName().ToLowerInvariant()} пароль):\n• "
                + string.Join("\n• ", validation.Errors));
        }

        user.Password = PasswordHasher.Hash(newPassword);
        user.PasswordPolicy = policy;
        user.PasswordChangedAt = DateTime.Now;
        _repository.Update(user);

        return OperationResult.Ok($"Пароль користувача «{user.UserName}» успішно збережено ({policy.ToDisplayName().ToLowerInvariant()}).");
    }
}
