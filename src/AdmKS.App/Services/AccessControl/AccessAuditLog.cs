// ============================================================================
// Файл: Services/AccessControl/AccessAuditLog.cs
// Призначення: ЖУРНАЛ ЗВЕРНЕНЬ ДО РЕСУРСІВ (Лаб. №2).
//
//   • кожне звернення користувача до файлу (перегляд, збереження, виконання),
//     а також кожна зміна мітки, записується з часом, ім'ям, операцією,
//     результатом (ДОЗВОЛЕНО / ЗАБОРОНЕНО) і причиною;
//   • записи зберігаються в пам'яті (для вікна «Журнал звернень»)
//     і дописуються у файл Database\access_log.txt;
//   • журнал дозволяє перевірити, що монітор звернень перехоплює ВСІ
//     звернення і правила дійсно працюють.
// ============================================================================

using System.Text;
using AdmKS.Models;

namespace AdmKS.Services;

/// <summary>Один запис журналу звернень.</summary>
public sealed record AccessAuditEntry(
    DateTime Time,
    string UserName,
    string Target,
    string Operation,
    bool Allowed,
    string Reason,
    string Source);

/// <summary>Журнал звернень: пам'ять + текстовий файл.</summary>
public sealed class AccessAuditLog
{
    private readonly string? _filePath;
    private readonly List<AccessAuditEntry> _entries = [];

    /// <param name="filePath">Файл журналу. null — лише в пам'яті (без запису на диск).</param>
    public AccessAuditLog(string? filePath) => _filePath = filePath;

    public string? Location => _filePath;

    /// <summary>[Лаб. №3] Джерело поточного часу для записів (за замовчуванням — системний годинник).</summary>
    public Func<DateTime> Clock { get; set; } = () => DateTime.Now;

    /// <summary>Записи поточного сеансу роботи програми (від найстаріших до найновіших).</summary>
    public IReadOnlyList<AccessAuditEntry> Entries => _entries.AsReadOnly();

    /// <summary>Подія для оновлення вікон, які показують журнал.</summary>
    public event Action<AccessAuditEntry>? EntryAdded;

    /// <summary>Записує звернення до ресурсу.</summary>
    public void Record(string userName, string target, AccessOperation operation, bool allowed, string reason, string source) =>
        Record(userName, target, operation.ToDisplayName(), allowed, reason, source);

    /// <summary>Записує довільну подію (наприклад, зміну мітки адміністратором).</summary>
    public void Record(string userName, string target, string operation, bool allowed, string reason, string source)
    {
        var entry = new AccessAuditEntry(Clock(), userName, target, operation, allowed, reason, source);
        _entries.Add(entry);
        AppendToFile(entry);
        EntryAdded?.Invoke(entry);
    }

    private void AppendToFile(AccessAuditEntry e)
    {
        if (_filePath is null)
            return;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            string line = $"{e.Time:yyyy-MM-dd HH:mm:ss} | {e.UserName} | {e.Target} | {e.Operation} | " +
                          $"{(e.Allowed ? "ДОЗВОЛЕНО" : "ЗАБОРОНЕНО")} | {e.Reason} | {e.Source}{Environment.NewLine}";
            File.AppendAllText(_filePath, line, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (IOException)
        {
            // Збій запису журналу не повинен ламати роботу програми:
            // запис усе одно лишається в пам'яті й видно у вікні журналу.
        }
    }
}
