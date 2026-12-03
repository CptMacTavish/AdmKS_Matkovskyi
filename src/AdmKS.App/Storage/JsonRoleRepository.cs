// ============================================================================
// Файл: Storage/JsonRoleRepository.cs
// Призначення: ЗБЕРЕЖЕННЯ РОЛЕЙ У ФАЙЛІ Database\roles.json (Лаб. №4).
//
// Структура файлу:
//   { "Version": 1,
//     "Roles":       [ { "Name", "Description", "Permissions": [ {FileName, Rights} ],
//                        "Inherits": [ ... ], "Time": { Days, From, To } } ],
//     "Assignments": [ { "UserName", "RoleName", "AssignedBy", "AssignedAt" } ] }
// Дані завантажуються в пам'ять при старті й записуються у файл після кожної зміни
// (через тимчасовий файл — щоб збій не пошкодив базу).
// ============================================================================

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AdmKS.Models;

namespace AdmKS.Storage;

/// <summary>База ролей у вигляді JSON-файлу.</summary>
public sealed class JsonRoleRepository : IRoleRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _filePath;
    private readonly RoleDatabaseFile _database;

    public JsonRoleRepository(string filePath)
    {
        _filePath = filePath;
        _database = Load();
    }

    public string Location => _filePath;

    public IReadOnlyList<Role> GetRoles() => _database.Roles.AsReadOnly();

    public Role? FindRole(string roleName) =>
        _database.Roles.FirstOrDefault(r => string.Equals(r.Name, roleName.Trim(), StringComparison.OrdinalIgnoreCase));

    public void AddRole(Role role)
    {
        if (FindRole(role.Name) is not null)
            throw new InvalidOperationException($"Роль «{role.Name}» вже існує.");
        _database.Roles.Add(role);
        Save();
    }

    public void UpdateRole(Role role)
    {
        if (!_database.Roles.Contains(role))
            throw new InvalidOperationException($"Ролі «{role.Name}» немає в базі.");
        Save();
    }

    public void RemoveRole(Role role)
    {
        _database.Roles.Remove(role);
        Save();
    }

    public IReadOnlyList<RoleAssignment> GetAssignments() => _database.Assignments.AsReadOnly();

    public void AddAssignment(RoleAssignment assignment)
    {
        _database.Assignments.Add(assignment);
        Save();
    }

    public void RemoveAssignment(RoleAssignment assignment)
    {
        _database.Assignments.Remove(assignment);
        Save();
    }

    public void SaveChanges() => Save();

    private RoleDatabaseFile Load()
    {
        if (!File.Exists(_filePath))
            return new RoleDatabaseFile();

        string json = File.ReadAllText(_filePath, Encoding.UTF8);
        return JsonSerializer.Deserialize<RoleDatabaseFile>(json, JsonOptions) ?? new RoleDatabaseFile();
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        string json = JsonSerializer.Serialize(_database, JsonOptions);

        string tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, _filePath, overwrite: true);
    }

    /// <summary>Коренева структура файлу roles.json.</summary>
    private sealed class RoleDatabaseFile
    {
        public int Version { get; set; } = 1;

        public List<Role> Roles { get; set; } = [];

        public List<RoleAssignment> Assignments { get; set; } = [];
    }
}
