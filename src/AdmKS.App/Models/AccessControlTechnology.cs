// ============================================================================
// Файл: Models/AccessControlTechnology.cs
// Призначення: ТЕХНОЛОГІЯ РОЗМЕЖУВАННЯ ДОСТУПУ, яку використовує додаток (Лаб. №3–4).
//
//   • Mandatory     — мандатне розмежування (Лаб. №2): рівні доступу і мітки;
//   • Discretionary — дискреційне розмежування (Лаб. №3): матриця доступу
//                     (списки доступу ресурсів) з обмеженнями за часом;
//   • RoleBased     — рольове розмежування (Лаб. №4): ролі з привілеями,
//                     ієрархією та обмеженням за часом, призначені користувачам.
// Технологію вибирає адміністратор; функції кожної технології працюють
// ЛИШЕ тоді, коли в налаштуваннях вибрано саме її.
// ============================================================================

namespace AdmKS.Models;

/// <summary>Технологія розмежування доступу до ресурсів.</summary>
public enum AccessControlTechnology
{
    /// <summary>Мандатне розмежування доступу (рівні та мітки конфіденційності).</summary>
    Mandatory = 0,

    /// <summary>Дискреційне розмежування доступу (матриця доступу).</summary>
    Discretionary = 1,

    /// <summary>[Лаб. №4] Рольове розмежування доступу (ролі та їхні привілеї).</summary>
    RoleBased = 2,
}

/// <summary>Назви та опис технологій для інтерфейсу.</summary>
public static class AccessControlTechnologies
{
    public static string ToDisplayName(this AccessControlTechnology technology) => technology switch
    {
        AccessControlTechnology.Mandatory => "Мандатне розмежування доступу",
        AccessControlTechnology.Discretionary => "Дискреційне розмежування доступу",
        AccessControlTechnology.RoleBased => "Рольове розмежування доступу",
        _ => technology.ToString(),
    };

    /// <summary>Коротка назва для рядка стану й заголовків.</summary>
    public static string ToShortName(this AccessControlTechnology technology) => technology switch
    {
        AccessControlTechnology.Mandatory => "мандатне",
        AccessControlTechnology.Discretionary => "дискреційне",
        AccessControlTechnology.RoleBased => "рольове",
        _ => technology.ToString(),
    };

    /// <summary>Пояснення принципу технології.</summary>
    public static string Description(this AccessControlTechnology technology) => technology switch
    {
        AccessControlTechnology.Mandatory =>
            "Доступ визначається порівнянням рівня доступу користувача з міткою конфіденційності ресурсу. " +
            "Рівні та мітки призначає лише адміністратор.",
        AccessControlTechnology.Discretionary =>
            "Доступ визначається матрицею доступу: для кожного ресурсу вказано, які користувачі й з якими правами " +
            "(r — перегляд, w — редагування і збереження, e — виконання) та в який час мають до нього доступ. " +
            "Правами керує власник ресурсу або адміністратор.",
        AccessControlTechnology.RoleBased =>
            "Доступ визначається ролями користувача: адміністратор створює ролі, надає їм привілеї на ресурси " +
            "(r, w, e) з обмеженням за часом, будує ієрархію ролей і призначає ролі користувачам. " +
            "Користувач отримує привілеї всіх своїх ролей, активних у поточний момент.",
        _ => string.Empty,
    };

    /// <summary>Чи реалізована технологія в цій версії додатку.</summary>
    public static bool IsImplemented(this AccessControlTechnology technology) =>
        technology is AccessControlTechnology.Mandatory or AccessControlTechnology.Discretionary
                   or AccessControlTechnology.RoleBased;
}
