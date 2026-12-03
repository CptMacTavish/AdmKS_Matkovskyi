// ============================================================================
// Файл: Models/DiscretionaryAccess.cs
// Призначення: ДАНІ ДИСКРЕЦІЙНОЇ МОДЕЛІ (Лаб. №3).
//
//   • DiscretionaryRight — права в комірці матриці доступу (можна комбінувати):
//       Read    (r) — перегляд вмісту файлу;
//       Write   (w) — редагування та збереження файлу;
//       Execute (e) — виконання (лише для .exe);
//   • TimeRestriction    — обмеження доступу за часом: дні тижня та проміжок
//                          часу доби, коли право діє (наприклад, Пн–Пт 08:00–18:00);
//   • AclEntry           — один запис списку доступу ресурсу:
//                          «користувач — права — обмеження за часом».
// Список доступу ресурсу = стовпець матриці доступу; права одного користувача
// на всі ресурси = рядок матриці (список повноважень).
// ============================================================================

namespace AdmKS.Models;

/// <summary>Права користувача на ресурс у дискреційній моделі.</summary>
[Flags]
public enum DiscretionaryRight
{
    None = 0,

    /// <summary>r — перегляд вмісту файлу.</summary>
    Read = 1,

    /// <summary>w — редагування та збереження файлу.</summary>
    Write = 2,

    /// <summary>e — виконання (запуск) .exe.</summary>
    Execute = 4,
}

/// <summary>
/// Обмеження за часом: право діє лише у вказані дні тижня і (необов'язково)
/// у проміжку годин [From; To). Якщо години не задано — право діє цілу добу
/// у дозволені дні. Якщо From &gt; To, проміжок переходить через північ (22:00–06:00).
/// </summary>
public sealed class TimeRestriction
{
    /// <summary>Дні тижня, коли право діє. Порожній список — щодня.</summary>
    public List<DayOfWeek> Days { get; set; } = [];

    /// <summary>Початок дозволеного проміжку (включно). null — години не обмежено.</summary>
    public TimeSpan? From { get; set; }

    /// <summary>Кінець дозволеного проміжку (не включно). null — години не обмежено.</summary>
    public TimeSpan? To { get; set; }

    /// <summary>Чи задано обмеження за годинами (інакше — лише за днями тижня).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasHours => From is not null && To is not null;

    /// <summary>Чи взагалі щось обмежено (дні не «щодня» або задано години).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEffective => HasHours || (Days.Count > 0 && Days.Distinct().Count() < 7);

    /// <summary>Чи дозволено доступ у момент <paramref name="moment"/>.</summary>
    public bool IsAllowedAt(DateTime moment)
    {
        if (Days.Count > 0 && !Days.Contains(moment.DayOfWeek))
            return false;

        if (!HasHours)
            return true;   // години не обмежено — уся доба дозволеного дня

        var time = moment.TimeOfDay;
        TimeSpan from = From!.Value, to = To!.Value;
        return from <= to
            ? time >= from && time < to
            : time >= from || time < to;   // проміжок через північ
    }

    /// <summary>Текст для таблиць: «Пн–Пт 08:00–18:00», «щодня 10:00–16:00», «Сб, Нд (цілу добу)».</summary>
    public override string ToString() => HasHours
        ? $"{DaysText(Days)} {From!.Value:hh\\:mm}–{To!.Value:hh\\:mm}"
        : $"{DaysText(Days)} (цілу добу)";

    /// <summary>Робочі дні (Пн–Пт).</summary>
    public static readonly DayOfWeek[] WorkDays =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    /// <summary>Дні тижня в українському порядку (з понеділка).</summary>
    public static readonly DayOfWeek[] WeekOrder =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
         DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    public static string DayShortName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Пн",
        DayOfWeek.Tuesday => "Вт",
        DayOfWeek.Wednesday => "Ср",
        DayOfWeek.Thursday => "Чт",
        DayOfWeek.Friday => "Пт",
        DayOfWeek.Saturday => "Сб",
        _ => "Нд",
    };

    /// <summary>
    /// Скорочений запис днів: «щодня», «Пн–Пт», «Пн–Сб», «Пн, Ср, Пт».
    /// Три і більше днів поспіль записуються проміжком.
    /// </summary>
    public static string DaysText(IReadOnlyCollection<DayOfWeek> days)
    {
        if (days.Count == 0 || days.Distinct().Count() == 7)
            return "щодня";

        var parts = new List<string>();
        var ordered = WeekOrder.Select(days.Contains).ToArray();
        for (int i = 0; i < ordered.Length; i++)
        {
            if (!ordered[i])
                continue;
            int start = i;
            while (i + 1 < ordered.Length && ordered[i + 1])
                i++;
            parts.Add(i - start >= 2
                ? $"{DayShortName(WeekOrder[start])}–{DayShortName(WeekOrder[i])}"
                : string.Join(", ", WeekOrder[start..(i + 1)].Select(DayShortName)));
        }
        return string.Join(", ", parts);
    }

    /// <summary>Момент у вигляді «Ср 02.12 11:00» — для пояснень у журналі.</summary>
    public static string MomentText(DateTime moment) => $"{DayShortName(moment.DayOfWeek)} {moment:dd.MM HH:mm}";
}

/// <summary>Запис у списку доступу ресурсу (комірка матриці доступу).</summary>
public sealed class AclEntry
{
    /// <summary>Користувач (суб'єкт), якому надано права.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>Надані права.</summary>
    public DiscretionaryRight Rights { get; set; }

    /// <summary>Обмеження за часом. null — право діє завжди.</summary>
    public TimeRestriction? Time { get; set; }

    /// <summary>Хто надав права (власник ресурсу або адміністратор).</summary>
    public string? GrantedBy { get; set; }

    public DateTime? GrantedAt { get; set; }
}

/// <summary>Функції для прав дискреційної моделі.</summary>
public static class DiscretionaryRights
{
    /// <summary>Яке право потрібне для операції.</summary>
    public static DiscretionaryRight RequiredRight(this AccessOperation operation) => operation switch
    {
        AccessOperation.Read => DiscretionaryRight.Read,
        AccessOperation.Write => DiscretionaryRight.Write,
        AccessOperation.Execute => DiscretionaryRight.Execute,
        _ => DiscretionaryRight.None,
    };

    /// <summary>Права, які мають сенс для типу ресурсу: для .exe — e, для інших — r, w.</summary>
    public static DiscretionaryRight ApplicableRights(this ResourceKind kind) => kind switch
    {
        ResourceKind.Executable => DiscretionaryRight.Execute,
        _ => DiscretionaryRight.Read | DiscretionaryRight.Write,
    };

    /// <summary>Текст прав: «перегляд, редагування і збереження», «виконання», «немає прав».</summary>
    public static string ToDisplayName(this DiscretionaryRight rights)
    {
        var parts = new List<string>();
        if (rights.HasFlag(DiscretionaryRight.Read)) parts.Add("перегляд");
        if (rights.HasFlag(DiscretionaryRight.Write)) parts.Add("редагування і збереження");
        if (rights.HasFlag(DiscretionaryRight.Execute)) parts.Add("виконання");
        return parts.Count == 0 ? "немає прав" : string.Join(", ", parts);
    }

    /// <summary>Позначення як у матриці доступу: «r», «r, w», «e», «–».</summary>
    public static string ToShortCode(this DiscretionaryRight rights)
    {
        var parts = new List<string>();
        if (rights.HasFlag(DiscretionaryRight.Read)) parts.Add("r");
        if (rights.HasFlag(DiscretionaryRight.Write)) parts.Add("w");
        if (rights.HasFlag(DiscretionaryRight.Execute)) parts.Add("e");
        return parts.Count == 0 ? "–" : string.Join(", ", parts);
    }
}
