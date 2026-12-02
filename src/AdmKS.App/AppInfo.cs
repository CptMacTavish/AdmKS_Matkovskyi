// ============================================================================
// Файл: AppInfo.cs
// Призначення: ВІДОМОСТІ ПРО ПРОГРАМУ ТА АВТОРА.
//
//   • заголовок головного вікна «АКС_Матковський»;
//   • група, прізвище та ім'я автора (пункт меню «Про автора»);
//   • префікс і кількість початкових користувачів (Matkovskyi_1 … Matkovskyi_5);
//   • початковий адміністратор (Matkovskyi_1).
// Щоб змінити будь-що з цього — достатньо змінити лише цей файл.
// ============================================================================

namespace AdmKS;

/// <summary>
/// Централізовані відомості про застосунок та автора.
/// Усі форми беруть ці дані звідси, тому зміна виконується в одному місці.
/// </summary>
public static class AppInfo
{
    /// <summary>Заголовок головного вікна: «Назва дисципліни_Прізвище».</summary>
    public const string WindowTitle = "АКС_Матковський";

    public const string AuthorGroup = "КСм-11";
    public const string AuthorLastName = "Матковський";
    public const string AuthorFirstName = "Станіслав";

    /// <summary>Префікс імен початкових користувачів: Matkovskyi_1 … Matkovskyi_5.</summary>
    public const string InitialUserPrefix = "Matkovskyi";
    public const int InitialUserCount = 5;

    /// <summary>Користувач, який стає адміністратором, якщо в базі ще немає жодного адміністратора.</summary>
    public const string InitialAdminUserName = InitialUserPrefix + "_1";
}
