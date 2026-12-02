// ============================================================================
// Файл: Schemes/MandatoryScheme.cs
// Призначення: СПРОЄКТОВАНА СХЕМА МАНДАТНОГО РОЗМЕЖУВАННЯ ДОСТУПУ (Лаб. №2, п. 1).
//
//   • рівні доступу п'яти користувачів Matkovskyi_1 … Matkovskyi_5;
//   • мітки конфіденційності п'яти ресурсів каталогу Data;
//   • вид моделі — ієрархічна.
// Схему застосовує адміністратор кнопкою «Застосувати спроєктовану схему»
// у вікні «Мандатне розмежування доступу» (функція
// AccessControlService.ApplyDesignedScheme). Після цього кожну мітку
// можна змінити окремо, а новим користувачам і ресурсам — призначити свою.
// ============================================================================

using AdmKS.Models;

namespace AdmKS;

/// <summary>Спроєктована схема: хто якого рівня і яка мітка в кожного файлу.</summary>
public static class MandatoryScheme
{
    /// <summary>Модель, для якої спроєктовано схему.</summary>
    public const AccessModelKind Model = AccessModelKind.Hierarchical;

    /// <summary>Рівні доступу користувачів (суб'єктів).</summary>
    public static IReadOnlyDictionary<string, SecurityLevel> UserClearances { get; } =
        new Dictionary<string, SecurityLevel>(StringComparer.OrdinalIgnoreCase)
        {
            [$"{AppInfo.InitialUserPrefix}_1"] = SecurityLevel.SpecialImportance, // адміністратор, доступ до всього
            [$"{AppInfo.InitialUserPrefix}_2"] = SecurityLevel.TopSecret,
            [$"{AppInfo.InitialUserPrefix}_3"] = SecurityLevel.Secret,
            [$"{AppInfo.InitialUserPrefix}_4"] = SecurityLevel.Secret,
            [$"{AppInfo.InitialUserPrefix}_5"] = SecurityLevel.Unclassified,
        };

    /// <summary>Мітки конфіденційності ресурсів (об'єктів) каталогу Data.</summary>
    public static IReadOnlyDictionary<string, SecurityLevel> ResourceLabels { get; } =
        new Dictionary<string, SecurityLevel>(StringComparer.OrdinalIgnoreCase)
        {
            ["Document_1.txt"] = SecurityLevel.Unclassified,
            ["Document_2.txt"] = SecurityLevel.Secret,
            ["Sample_Program.exe"] = SecurityLevel.Secret,
            ["Image.png"] = SecurityLevel.TopSecret,
            ["Document_3.txt"] = SecurityLevel.SpecialImportance,
        };
}
