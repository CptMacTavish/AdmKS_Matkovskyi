// ============================================================================
// Файл: Schemes/RoleBasedScheme.cs
// Призначення: СПРОЄКТОВАНІ ПРАВИЛА РОЛЬОВОГО РОЗМЕЖУВАННЯ ДОСТУПУ (Лаб. №4, п. 2).
//
// Три ролі, їхні привілеї (r — перегляд, w — редагування і збереження,
// e — виконання) та обмеження доступу за часом (коли роль активна):
//
//   Роль        Час дії               Document_1  Document_2  Sample_Program  Image.png  Document_3
//   Оператор    Пн–Пт 08:00–18:00     r, w        r           e               –          –
//   Дизайнер    Пн–Сб 09:00–20:00     r           r, w        –               r, w       –
//   Керівник    щодня 07:00–22:00     власний привілей: Document_3 — r, w;
//                                     УСПАДКОВУЄ ролі «Оператор» і «Дизайнер»
//                                     (у свій час дії): r, w | r, w | e | r, w | r, w
//
// Призначення ролей користувачам:
//   Matkovskyi_1 — Керівник;            Matkovskyi_2 — Оператор + Дизайнер;
//   Matkovskyi_3 — Оператор;            Matkovskyi_4 — Дизайнер;
//   Matkovskyi_5 — Оператор.
// Схему застосовує адміністратор кнопкою «Застосувати спроєктовану схему ролей».
// ============================================================================

using AdmKS.Models;

namespace AdmKS;

/// <summary>Спроєктовані ролі, їхні привілеї та призначення ролей користувачам.</summary>
public static class RoleBasedScheme
{
    public const string Operator = "Оператор";
    public const string Designer = "Дизайнер";
    public const string Manager = "Керівник";

    private const DiscretionaryRight R = DiscretionaryRight.Read;
    private const DiscretionaryRight RW = DiscretionaryRight.Read | DiscretionaryRight.Write;
    private const DiscretionaryRight E = DiscretionaryRight.Execute;

    /// <summary>Опис однієї спроєктованої ролі.</summary>
    public sealed record RoleDefinition(
        string Name,
        string Description,
        TimeRestriction? Time,
        IReadOnlyList<string> Inherits,
        IReadOnlyList<(string FileName, DiscretionaryRight Rights)> Permissions);

    /// <summary>Три ролі в порядку створення (молодші — першими, щоб їх можна було успадкувати).</summary>
    public static IReadOnlyList<RoleDefinition> Roles() =>
    [
        new(Operator, "Робота з документами та запуск програми в робочий час",
            new TimeRestriction { Days = [.. TimeRestriction.WorkDays], From = TimeSpan.FromHours(8), To = TimeSpan.FromHours(18) },
            [],
            [("Document_1.txt", RW), ("Document_2.txt", R), ("Sample_Program.exe", E)]),

        new(Designer, "Робота із зображенням і супровідним документом",
            new TimeRestriction
            {
                Days = [.. TimeRestriction.WorkDays, DayOfWeek.Saturday],
                From = TimeSpan.FromHours(9),
                To = TimeSpan.FromHours(20),
            },
            [],
            [("Image.png", RW), ("Document_2.txt", RW), ("Document_1.txt", R)]),

        new(Manager, "Керівник: конфіденційний Document_3 і всі привілеї ролей «Оператор» та «Дизайнер»",
            new TimeRestriction { Days = [], From = TimeSpan.FromHours(7), To = TimeSpan.FromHours(22) },
            [Operator, Designer],
            [("Document_3.txt", RW)]),
    ];

    /// <summary>Призначення ролей користувачам (UA).</summary>
    public static IReadOnlyList<(string UserName, string RoleName)> Assignments() =>
    [
        ("Matkovskyi_1", Manager),
        ("Matkovskyi_2", Operator),
        ("Matkovskyi_2", Designer),
        ("Matkovskyi_3", Operator),
        ("Matkovskyi_4", Designer),
        ("Matkovskyi_5", Operator),
    ];
}
