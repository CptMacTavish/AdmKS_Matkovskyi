// ============================================================================
// Файл: Security/Access/AccessDecision.cs
// Призначення: СПІЛЬНІ РЕЗУЛЬТАТИ РІШЕНЬ ПРО ДОСТУП (Лаб. №2–3).
// Ними користуються ОБИДВІ технології розмежування доступу — і мандатна
// (MandatoryAccessPolicy), і дискреційна (DiscretionaryAccessPolicy):
//
//   • AccessDecision  — рішення монітора звернень щодо ОДНІЄЇ операції:
//                       дозволено / заборонено + пояснення причини;
//   • AccessRights    — обсяг прав користувача на ресурс: немає / лише читання /
//                       повний доступ / [Лаб. №3] поза дозволеним часом;
//   • RightsDecision  — підсумок для матриці й таблиць: обсяг прав + пояснення
//                       + (необов'язково) власний текст клітинки.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Security;

/// <summary>Рішення монітора звернень: дозволено чи ні та пояснення причини.</summary>
public sealed record AccessDecision(bool Allowed, string Reason)
{
    public static AccessDecision Allow(string reason) => new(true, reason);
    public static AccessDecision Deny(string reason) => new(false, reason);
}

/// <summary>Обсяг прав користувача на ресурс.</summary>
public enum AccessRights
{
    /// <summary>Доступ заборонено.</summary>
    None = 0,

    /// <summary>Лише читання (перегляд): у мандатній моделі — рівень користувача на один нижчий за мітку.</summary>
    ReadOnly = 1,

    /// <summary>Повний доступ: читання та редагування (для .exe — виконання).</summary>
    Full = 2,

    /// <summary>[Лаб. №3] Права надано, але зараз поза дозволеним часом — доступ заборонено.</summary>
    OutsideTime = 3,
}

/// <summary>
/// Підсумкове рішення про обсяг прав + пояснення (для матриці й таблиць).
/// [Лаб. №3] <paramref name="Text"/> — власний текст клітинки (дискреційна модель:
/// надані права r / w / e та обмеження за часом).
/// </summary>
public sealed record RightsDecision(AccessRights Rights, ResourceKind Kind, string Reason, string? Text = null)
{
    /// <summary>Чи є зараз хоч якийсь доступ (читання або повний).</summary>
    public bool Any => Rights is AccessRights.ReadOnly or AccessRights.Full;

    /// <summary>Чи доступ повний.</summary>
    public bool Full => Rights == AccessRights.Full;

    /// <summary>Текст для матриці: «читання», «читання та редагування», «виконання» або «заборонено».</summary>
    public string DisplayName => Text ?? Rights switch
    {
        AccessRights.Full => Kind == ResourceKind.Executable ? "виконання" : "читання та редагування",
        AccessRights.ReadOnly => "читання",
        AccessRights.OutsideTime => "поза дозволеним часом",
        _ => "заборонено",
    };
}
