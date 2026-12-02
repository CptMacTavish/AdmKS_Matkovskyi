// ============================================================================
// Файл: Security/Access/DiscretionaryAccessPolicy.cs
// Призначення: ПРАВИЛА ДИСКРЕЦІЙНОГО РОЗМЕЖУВАННЯ ДОСТУПУ (Лаб. №3) — «служба
// авторизації»: за матрицею доступу вирішує, чи дозволено запит. Лише логіка:
// без файлів, бази і вікон.
//
//   • Decide()       — рішення для «користувач — ресурс — операція — момент часу»:
//       1) операція має бути визначена для типу ресурсу;
//       2) користувач має бути у списку доступу ресурсу (комірка матриці не порожня);
//       3) у комірці має бути потрібне право: r — перегляд, w — редагування
//          і збереження, e — виконання;
//       4) якщо для права задано обмеження за часом — поточний момент має
//          потрапляти у дозволені дні тижня та проміжок часу;
//   • DecideRights() — підсумок для матриці: які права надано, чи діють вони зараз
//                      і з якими обмеженнями за часом.
// Правила однакові для всіх, у тому числі для адміністратора: він має лише ті
// права, що записані в матриці (але може змінювати права на будь-який ресурс).
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Security;

/// <summary>Правила дискреційного розмежування доступу.</summary>
public static class DiscretionaryAccessPolicy
{
    /// <summary>
    /// Приймає рішення щодо операції <paramref name="operation"/> користувача над ресурсом
    /// у момент <paramref name="moment"/>. Якщо будь-яка умова не виконується — заборонено.
    /// </summary>
    public static AccessDecision Decide(User user, Resource resource, AccessOperation operation, DateTime moment)
    {
        if (!resource.Kind.FullAccessOperations().Contains(operation))
            return AccessDecision.Deny(
                $"Операція «{operation.ToDisplayName()}» не визначена для типу «{resource.Kind.ToDisplayName()}».");

        // Порожня комірка матриці — немає жодних прав.
        if (resource.FindAclEntry(user.UserName) is not { } entry)
            return AccessDecision.Deny(
                $"У матриці доступу для «{user.UserName}» на «{resource.FileName}» прав немає.");

        var required = operation.RequiredRight();
        if (!entry.Rights.HasFlag(required))
            return AccessDecision.Deny(
                $"Матриця доступу: «{user.UserName}» має права «{entry.Rights.ToShortCode()}», " +
                $"права «{required.ToShortCode()}» ({operation.ToDisplayName()}) немає.");

        // Обмеження за часом.
        if (entry.Time is { } time && !time.IsAllowedAt(moment))
            return AccessDecision.Deny(
                $"Право «{required.ToShortCode()}» діє лише {time}; зараз {TimeRestriction.MomentText(moment)} — " +
                "поза дозволеним часом.");

        return AccessDecision.Allow(
            $"Матриця доступу: право «{required.ToShortCode()}» ({operation.ToDisplayName()})" +
            (entry.Time is { } t ? $", {t}, зараз {TimeRestriction.MomentText(moment)}." : ", без обмеження за часом."));
    }

    /// <summary>
    /// Підсумкові права користувача на ресурс у момент <paramref name="moment"/>:
    ///   • Full        — дозволено всі операції типу (перегляд і редагування / виконання);
    ///   • ReadOnly    — дозволено лише перегляд;
    ///   • OutsideTime — права надано, але зараз поза дозволеним часом;
    ///   • None        — прав немає.
    /// Текст клітинки містить надані права (r / w / e) і обмеження за часом.
    /// </summary>
    public static RightsDecision DecideRights(User user, Resource resource, DateTime moment)
    {
        var entry = resource.FindAclEntry(user.UserName);
        var granted = (entry?.Rights ?? DiscretionaryRight.None) & resource.Kind.ApplicableRights();
        if (entry is null || granted == DiscretionaryRight.None)
            return new RightsDecision(AccessRights.None, resource.Kind,
                Decide(user, resource, resource.Kind.FullAccessOperations()[0], moment).Reason, "немає прав");

        string rightsText = $"{granted.ToShortCode()} ({RightsWords(resource.Kind, granted)})";
        string timeText = entry.Time is { } t ? $"\n{t}" : "";

        var operations = resource.Kind.FullAccessOperations();
        var decisions = operations.Select(op => Decide(user, resource, op, moment)).ToList();

        if (decisions.All(d => d.Allowed))
            return new RightsDecision(AccessRights.Full, resource.Kind, decisions[0].Reason, rightsText + timeText);

        if (entry.Time is { } time && !time.IsAllowedAt(moment))
            return new RightsDecision(AccessRights.OutsideTime, resource.Kind,
                $"Надано «{granted.ToShortCode()}», але право діє лише {time}; " +
                $"зараз {TimeRestriction.MomentText(moment)} — доступ заборонено.",
                $"{rightsText} — зараз заборонено{timeText}");

        var read = Decide(user, resource, AccessOperation.Read, moment);
        if (read.Allowed)
            return new RightsDecision(AccessRights.ReadOnly, resource.Kind, read.Reason, rightsText + timeText);

        return new RightsDecision(AccessRights.None, resource.Kind, decisions.First(d => !d.Allowed).Reason, "немає прав");
    }

    /// <summary>Слова для матриці: «перегляд», «перегляд, редагування», «виконання».</summary>
    private static string RightsWords(ResourceKind kind, DiscretionaryRight rights)
    {
        if (kind == ResourceKind.Executable)
            return "виконання";
        return (rights.HasFlag(DiscretionaryRight.Read), rights.HasFlag(DiscretionaryRight.Write)) switch
        {
            (true, true) => "перегляд, редагування",
            (true, false) => "перегляд",
            (false, true) => "лише запис",
            _ => "немає прав",
        };
    }
}
