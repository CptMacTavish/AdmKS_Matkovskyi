// ============================================================================
// Файл: Storage/IRoleRepository.cs
// Призначення: АБСТРАКЦІЯ СХОВИЩА РОЛЕЙ (Лаб. №4) — ролі з їхніми привілеями
// (множини R і PA) та призначення ролей користувачам (множина UA).
// Реалізація — JsonRoleRepository (Database\roles.json).
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Storage;

/// <summary>Сховище ролей і призначень ролей користувачам.</summary>
public interface IRoleRepository
{
    /// <summary>Шлях до бази ролей (для відображення в UI).</summary>
    string Location { get; }

    IReadOnlyList<Role> GetRoles();

    /// <summary>Пошук ролі без урахування регістру. null — ролі немає.</summary>
    Role? FindRole(string roleName);

    void AddRole(Role role);

    /// <summary>Зберігає зміни існуючої ролі.</summary>
    void UpdateRole(Role role);

    void RemoveRole(Role role);

    IReadOnlyList<RoleAssignment> GetAssignments();

    void AddAssignment(RoleAssignment assignment);

    void RemoveAssignment(RoleAssignment assignment);

    /// <summary>Зберігає зміни кількох записів одразу (перейменування ролі тощо).</summary>
    void SaveChanges();
}
