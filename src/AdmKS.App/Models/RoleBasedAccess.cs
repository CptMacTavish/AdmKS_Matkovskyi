// ============================================================================
// Файл: Models/RoleBasedAccess.cs
// Призначення: ДАНІ РОЛЬОВОЇ МОДЕЛІ (Лаб. №4, RBAC — Role-Based Access Control).
//
// Система описується множинами з теоретичних відомостей:
//   • U  — користувачі (Models/User.cs);
//   • R  — ролі: Role;
//   • P  — повноваження (привілеї): RolePermission = «ресурс + права r / w / e»;
//   • PA — призначення привілеїв ролям: Role.Permissions;
//   • UA — призначення ролей користувачам: RoleAssignment («користувач — роль»);
//   • ієрархія ролей: Role.Inherits — роль УСПАДКОВУЄ привілеї інших (молодших) ролей;
//   • обмеження доступу: Role.Time — роль активна лише у вказані дні / години
//     (поза цим часом привілеї ролі не діють);
//   • сеанс C — набір ролей користувача, АКТИВНИХ у поточний момент часу.
// Права r / w / e — ті самі, що й у дискреційній моделі (DiscretionaryRight).
// ============================================================================

namespace AdmKS.Models;

/// <summary>Роль: назва, опис, привілеї на ресурси, успадковані ролі та час дії.</summary>
public sealed class Role
{
    /// <summary>Унікальна назва ролі (наприклад, «Оператор»).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Опис обов'язків ролі.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Привілеї ролі (PA): права на окремі ресурси.</summary>
    public List<RolePermission> Permissions { get; set; } = [];

    /// <summary>Ролі, привілеї яких успадковує ця роль (ієрархія ролей).</summary>
    public List<string> Inherits { get; set; } = [];

    /// <summary>Обмеження за часом: коли роль активна. null — завжди.</summary>
    public TimeRestriction? Time { get; set; }

    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }

    /// <summary>Власний привілей ролі на ресурс (без успадкованих) або null.</summary>
    public RolePermission? FindPermission(string fileName) =>
        Permissions.FirstOrDefault(p => string.Equals(p.FileName, fileName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Чи активна роль у момент <paramref name="moment"/>.</summary>
    public bool IsActiveAt(DateTime moment) => Time is null || Time.IsAllowedAt(moment);

    /// <summary>Текст часу дії: «Пн–Пт 08:00–18:00» або «завжди».</summary>
    public string TimeText => Time?.ToString() ?? "завжди";
}

/// <summary>Привілей ролі: права r / w / e на один ресурс.</summary>
public sealed class RolePermission
{
    public string FileName { get; set; } = string.Empty;

    public DiscretionaryRight Rights { get; set; }
}

/// <summary>Призначення ролі користувачу (елемент множини UA).</summary>
public sealed class RoleAssignment
{
    public string UserName { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    /// <summary>Хто призначив роль (адміністратор).</summary>
    public string? AssignedBy { get; set; }

    public DateTime? AssignedAt { get; set; }
}

/// <summary>Ефективний привілей: права на ресурс і роль, від якої їх отримано.</summary>
/// <param name="FileName">Ресурс.</param>
/// <param name="Rights">Права.</param>
/// <param name="Source">Роль, якій привілей надано безпосередньо (власна або успадкована).</param>
public sealed record EffectivePermission(string FileName, DiscretionaryRight Rights, string Source);
