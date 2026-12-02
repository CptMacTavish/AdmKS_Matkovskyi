// ============================================================================
// Файл: Storage/JsonResourceRepository.cs
// Призначення: БАЗА РЕСУРСІВ У ФАЙЛІ resources.json (Лаб. №2).
//
//   • зберігає для кожного файлу каталогу Data його тип і мітку конфіденційності,
//     а також вид мандатної моделі (ієрархічна / неієрархічна);
//   • [Лаб. №3] для кожного файлу — власника і список доступу (стовпець матриці
//     доступу), а також вибрану технологію розмежування доступу;
//   • мітки зберігаються ОКРЕМО від самих файлів: редагування документа
//     не може змінити або «загубити» його мітку;
//   • запис іде через тимчасовий файл, щоб база не пошкодилась при збої.
// ============================================================================

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AdmKS.Models;

namespace AdmKS.Storage;

/// <summary>
/// База ресурсів у вигляді JSON-файлу. Дані завантажуються в пам'ять при старті
/// й записуються у файл після кожної зміни.
/// </summary>
public sealed class JsonResourceRepository : IResourceRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _filePath;
    private readonly ResourceDatabaseFile _database;

    public JsonResourceRepository(string filePath)
    {
        _filePath = filePath;
        _database = Load();
    }

    public string Location => _filePath;

    public AccessModelKind AccessModel => _database.AccessModel;

    public void SetAccessModel(AccessModelKind model)
    {
        _database.AccessModel = model;
        Save();
    }

    public AccessControlTechnology Technology => _database.Technology;

    public void SetTechnology(AccessControlTechnology technology)
    {
        _database.Technology = technology;
        Save();
    }

    public IReadOnlyList<Resource> GetAll() => _database.Resources.AsReadOnly();

    public Resource? Find(string fileName) =>
        _database.Resources.FirstOrDefault(r => string.Equals(r.FileName, fileName, StringComparison.OrdinalIgnoreCase));

    public void Add(Resource resource)
    {
        if (Find(resource.FileName) is not null)
            throw new InvalidOperationException($"Ресурс «{resource.FileName}» вже зареєстровано.");

        _database.Resources.Add(resource);
        Save();
    }

    public void Update(Resource resource)
    {
        if (!_database.Resources.Contains(resource))
            throw new InvalidOperationException($"Ресурсу «{resource.FileName}» немає в базі.");

        Save();
    }

    private ResourceDatabaseFile Load()
    {
        if (!File.Exists(_filePath))
            return new ResourceDatabaseFile();

        string json = File.ReadAllText(_filePath, Encoding.UTF8);
        return JsonSerializer.Deserialize<ResourceDatabaseFile>(json, JsonOptions) ?? new ResourceDatabaseFile();
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        string json = JsonSerializer.Serialize(_database, JsonOptions);

        string tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, _filePath, overwrite: true);
    }

    /// <summary>Коренева структура файлу resources.json.</summary>
    private sealed class ResourceDatabaseFile
    {
        public int Version { get; set; } = 1;

        /// <summary>Вид мандатної моделі. За замовчуванням — ієрархічна.</summary>
        public AccessModelKind AccessModel { get; set; } = AccessModelKind.Hierarchical;

        /// <summary>[Лаб. №3] Технологія розмежування. За замовчуванням — мандатна (як у Лаб. №2).</summary>
        public AccessControlTechnology Technology { get; set; } = AccessControlTechnology.Mandatory;

        public List<Resource> Resources { get; set; } = [];
    }
}
