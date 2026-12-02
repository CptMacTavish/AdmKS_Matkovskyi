// ============================================================================
// Файл: Schemes/DiscretionaryScheme.cs
// Призначення: СПРОЄКТОВАНА МАТРИЦЯ ДОСТУПУ ДИСКРЕЦІЙНОЇ МОДЕЛІ (Лаб. №3, п. 1).
//
// r — перегляд, w — редагування і збереження, e — виконання;
// у дужках — обмеження доступу за часом:
//
//                 Document_1      Document_2      Sample_Program  Image.png        Document_3
//  Matkovskyi_1   r, w            r, w            e               r, w             r, w
//  Matkovskyi_2   r, w            r, w (Т1)       e               r, w             r (Т1)
//  Matkovskyi_3   r               r, w            e (Т1)          r (Т4)           –
//  Matkovskyi_4   r, w            –               e               r, w (Т2)        r
//  Matkovskyi_5   r, w (Т3)       r               –               r (Т1)           –
//
//  Т1 — Пн–Пт 08:00–18:00 (робочий час);  Т2 — щодня 10:00–16:00;
//  Т3 — щодня 08:00–22:00;  Т4 — Пн, Ср, Пт цілу добу (лише дні, без годин).
// Власник Image.png — Matkovskyi_2 (сам визначає доступ до свого файлу),
// власник решти ресурсів — адміністратор Matkovskyi_1.
// Схему застосовує адміністратор кнопкою «Застосувати спроєктовану матрицю».
// ============================================================================

using AdmKS.Models;

namespace AdmKS;

/// <summary>Спроєктовані власники ресурсів і матриця доступу.</summary>
public static class DiscretionaryScheme
{
    private const DiscretionaryRight R = DiscretionaryRight.Read;
    private const DiscretionaryRight RW = DiscretionaryRight.Read | DiscretionaryRight.Write;
    private const DiscretionaryRight E = DiscretionaryRight.Execute;

    /// <summary>Т1 — робочий час: Пн–Пт 08:00–18:00.</summary>
    public static TimeRestriction WorkHours() => new()
    {
        Days = [.. TimeRestriction.WorkDays],
        From = new TimeSpan(8, 0, 0),
        To = new TimeSpan(18, 0, 0),
    };

    /// <summary>Щодня у проміжку [from; to) годин (Т2, Т3).</summary>
    public static TimeRestriction Daily(int from, int to) => new()
    {
        Days = [],
        From = TimeSpan.FromHours(from),
        To = TimeSpan.FromHours(to),
    };

    /// <summary>Т4 — лише дні тижня (Пн, Ср, Пт), години не обмежено: право діє цілу добу.</summary>
    public static TimeRestriction MonWedFri() => new()
    {
        Days = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
    };

    /// <summary>Власники ресурсів.</summary>
    public static readonly IReadOnlyDictionary<string, string> Owners = new Dictionary<string, string>
    {
        ["Document_1.txt"] = "Matkovskyi_1",
        ["Document_2.txt"] = "Matkovskyi_1",
        ["Sample_Program.exe"] = "Matkovskyi_1",
        ["Image.png"] = "Matkovskyi_2",
        ["Document_3.txt"] = "Matkovskyi_1",
    };

    /// <summary>Непорожні комірки матриці доступу: ресурс → користувач → права (+ обмеження за часом).</summary>
    public static IReadOnlyList<(string FileName, string UserName, DiscretionaryRight Rights, TimeRestriction? Time)> Entries() =>
    [
        ("Document_1.txt", "Matkovskyi_1", RW, null),
        ("Document_1.txt", "Matkovskyi_2", RW, null),
        ("Document_1.txt", "Matkovskyi_3", R, null),
        ("Document_1.txt", "Matkovskyi_4", RW, null),
        ("Document_1.txt", "Matkovskyi_5", RW, Daily(8, 22)),

        ("Document_2.txt", "Matkovskyi_1", RW, null),
        ("Document_2.txt", "Matkovskyi_2", RW, WorkHours()),
        ("Document_2.txt", "Matkovskyi_3", RW, null),
        ("Document_2.txt", "Matkovskyi_5", R, null),

        ("Sample_Program.exe", "Matkovskyi_1", E, null),
        ("Sample_Program.exe", "Matkovskyi_2", E, null),
        ("Sample_Program.exe", "Matkovskyi_3", E, WorkHours()),
        ("Sample_Program.exe", "Matkovskyi_4", E, null),

        ("Image.png", "Matkovskyi_1", RW, null),
        ("Image.png", "Matkovskyi_2", RW, null),
        ("Image.png", "Matkovskyi_3", R, MonWedFri()),
        ("Image.png", "Matkovskyi_4", RW, Daily(10, 16)),
        ("Image.png", "Matkovskyi_5", R, WorkHours()),

        ("Document_3.txt", "Matkovskyi_1", RW, null),
        ("Document_3.txt", "Matkovskyi_2", R, WorkHours()),
        ("Document_3.txt", "Matkovskyi_4", R, null),
    ];
}
