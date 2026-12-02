// ============================================================================
// Файл: Models/Resource.cs
// Призначення: ОПИС РЕСУРСУ (об'єкта доступу) — файлу з каталогу Data.
//
//   • ResourceKind  — тип ресурсу: текстовий документ, графічний файл,
//                     виконуваний файл; визначається за розширенням файлу;
//   • AccessOperation — дії над ресурсом: перегляд (читання), редагування
//                     і збереження (запис), виконання;
//   • Resource      — запис у базі ресурсів: ім'я файлу, тип, мітка
//                     конфіденційності, хто і коли зареєстрував / змінив мітку;
//                     [Лаб. №3] власник ресурсу і його список доступу;
//   • ResourceKinds — функції: тип за розширенням, назви українською,
//                     перелік операцій, що складають «повний доступ».
// ============================================================================

using System.Text.Json.Serialization;

namespace AdmKS.Models;

/// <summary>Тип ресурсу — від нього залежить, з яких операцій складається повний доступ.</summary>
public enum ResourceKind
{
    /// <summary>Текстовий документ (.txt): перегляд, редагування, збереження.</summary>
    Text,

    /// <summary>Графічний файл (.png, .jpg, .bmp, .gif): перегляд, редагування, збереження.</summary>
    Image,

    /// <summary>Виконуваний файл (.exe): виконання.</summary>
    Executable,
}

/// <summary>Операція доступу суб'єкта до об'єкта.</summary>
public enum AccessOperation
{
    /// <summary>Перегляд вмісту файлу (читання).</summary>
    Read,

    /// <summary>Редагування та збереження файлу (запис).</summary>
    Write,

    /// <summary>Запуск виконуваного файлу.</summary>
    Execute,
}

/// <summary>
/// Ресурс (об'єкт) мандатної моделі. Мітка конфіденційності зберігається
/// окремо від вмісту файлу, тому редагування файлу її не змінює.
/// </summary>
public sealed class Resource
{
    /// <summary>Ім'я файлу в каталозі Data (наприклад, Document_1.txt).</summary>
    public string FileName { get; set; } = string.Empty;

    public ResourceKind Kind { get; set; }

    /// <summary>
    /// Мітка конфіденційності. null — мітку ще не призначено: до такого ресурсу
    /// доступ заборонено всім (немає «непомічених» об'єктів, що були б відкриті).
    /// </summary>
    public SecurityLevel? Label { get; set; }

    public DateTime RegisteredAt { get; set; }

    /// <summary>Хто останнім призначив мітку (адміністратор або «система» для нового файлу).</summary>
    public string? LabelAssignedBy { get; set; }

    public DateTime? LabelAssignedAt { get; set; }

    [JsonIgnore]
    public bool HasLabel => Label is not null;

    // ---------------- [Лаб. №3] Дискреційна модель ----------------

    /// <summary>
    /// Власник ресурсу: визначає, хто й з якими правами має доступ до ресурсу.
    /// null — власника не призначено (правами керує лише адміністратор).
    /// </summary>
    public string? Owner { get; set; }

    /// <summary>
    /// Список доступу — стовпець матриці доступу: хто й які права має на цей ресурс.
    /// Користувача немає в списку — доступу немає.
    /// </summary>
    public List<AclEntry> Acl { get; set; } = [];

    /// <summary>Запис списку доступу для користувача або null.</summary>
    public AclEntry? FindAclEntry(string userName) =>
        Acl.FirstOrDefault(e => string.Equals(e.UserName, userName, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Функції для типів ресурсів та операцій.</summary>
public static class ResourceKinds
{
    private static readonly string[] TextExtensions = [".txt"];
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif"];
    private static readonly string[] ExecutableExtensions = [".exe"];

    /// <summary>
    /// Визначає тип ресурсу за розширенням файлу.
    /// null — тип не підтримується (такий файл не можна зареєструвати як ресурс).
    /// </summary>
    public static ResourceKind? FromFileName(string fileName)
    {
        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (TextExtensions.Contains(ext)) return ResourceKind.Text;
        if (ImageExtensions.Contains(ext)) return ResourceKind.Image;
        if (ExecutableExtensions.Contains(ext)) return ResourceKind.Executable;
        return null;
    }

    /// <summary>Фільтр для вікна вибору файлу (лише підтримувані типи).</summary>
    public const string OpenFileFilter =
        "Підтримувані ресурси|*.txt;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.exe|" +
        "Текстові документи|*.txt|Графічні файли|*.png;*.jpg;*.jpeg;*.bmp;*.gif|Виконувані файли|*.exe";

    public static string ToDisplayName(this ResourceKind kind) => kind switch
    {
        ResourceKind.Text => "Текстовий документ",
        ResourceKind.Image => "Графічний файл",
        ResourceKind.Executable => "Виконуваний файл",
        _ => kind.ToString(),
    };

    public static string ToDisplayName(this AccessOperation operation) => operation switch
    {
        AccessOperation.Read => "перегляд",
        AccessOperation.Write => "редагування і збереження",
        AccessOperation.Execute => "виконання",
        _ => operation.ToString(),
    };

    /// <summary>
    /// Операції, з яких складається ПОВНИЙ доступ до ресурсу (вимога завдання):
    ///   • текстові та графічні файли — перегляд + редагування і збереження;
    ///   • виконуваний файл — виконання.
    /// </summary>
    public static IReadOnlyList<AccessOperation> FullAccessOperations(this ResourceKind kind) => kind switch
    {
        ResourceKind.Executable => [AccessOperation.Execute],
        _ => [AccessOperation.Read, AccessOperation.Write],
    };

    /// <summary>Короткий опис повного доступу для таблиць: «перегляд, редагування, збереження».</summary>
    public static string FullAccessDescription(this ResourceKind kind) => kind switch
    {
        ResourceKind.Executable => "виконання",
        _ => "перегляд, редагування, збереження",
    };
}
