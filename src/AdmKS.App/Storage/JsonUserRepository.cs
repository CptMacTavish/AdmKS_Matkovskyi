// ============================================================================
// Файл: Storage/JsonUserRepository.cs
// Призначення: БАЗА ДАНИХ КОРИСТУВАЧІВ У ФАЙЛІ users.json.
//
//   • при запуску читає файл у пам'ять;
//   • після кожної зміни (новий користувач, новий пароль) записує файл заново;
//   • запис іде через тимчасовий файл, щоб база не пошкодилась при збої.
// ============================================================================

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AdmKS.Models;

namespace AdmKS.Storage;

/// <summary>
/// База даних користувачів у вигляді JSON-файлу.
/// Дані завантажуються в пам'ять при старті й записуються у файл після кожної зміни.
/// </summary>
public sealed class JsonUserRepository : IUserRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        // Кирилиця в іменах зберігається як є, а не у вигляді \uXXXX —
        // файл зручно переглядати для демонстрації результату.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _filePath;
    private readonly List<User> _users;

    public JsonUserRepository(string filePath)
    {
        _filePath = filePath;
        _users = Load();
    }

    public string Location => _filePath;

    public IReadOnlyList<User> GetAll() => _users.AsReadOnly();

    public User? Find(string userName) =>
        _users.FirstOrDefault(u => string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase));

    public void Add(User user)
    {
        if (Find(user.UserName) is not null)
            throw new InvalidOperationException($"Користувач «{user.UserName}» вже існує.");

        _users.Add(user);
        Save();
    }

    public void Update(User user)
    {
        // Об'єкти User живуть у списку _users, тож зміни вже в пам'яті —
        // залишається лише перевірити, що це наш запис, і зберегти файл.
        if (!_users.Contains(user))
            throw new InvalidOperationException($"Користувача «{user.UserName}» немає в базі.");

        Save();
    }

    private List<User> Load()
    {
        if (!File.Exists(_filePath))
            return [];

        string json = File.ReadAllText(_filePath, Encoding.UTF8);
        var database = JsonSerializer.Deserialize<UserDatabaseFile>(json, JsonOptions);
        return database?.Users ?? [];
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);

        var database = new UserDatabaseFile { Users = _users };
        string json = JsonSerializer.Serialize(database, JsonOptions);

        // Запис через тимчасовий файл: якщо програма впаде під час запису,
        // попередня версія бази залишиться неушкодженою.
        string tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, _filePath, overwrite: true);
    }

    /// <summary>Коренева структура файлу. Поле Version — для майбутніх міграцій формату.</summary>
    private sealed class UserDatabaseFile
    {
        public int Version { get; set; } = 1;
        public List<User> Users { get; set; } = [];
    }
}
