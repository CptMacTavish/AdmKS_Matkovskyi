// ============================================================================
// Файл: Models/AccessModelKind.cs
// Призначення: ВИД МАНДАТНОЇ МОДЕЛІ, за якою приймається рішення про доступ.
//
//   • Hierarchical    — ієрархічна модель (основна): доступ надається, якщо
//                       рівень доступу користувача НЕ НИЖЧИЙ за мітку файлу;
//   • NonHierarchical — неієрархічна модель: доступ надається лише при
//                       РІВНОСТІ рівня доступу користувача і мітки файлу.
// Обидва варіанти описані в теоретичних відомостях до лабораторної роботи.
// Модель обирає адміністратор у вікні «Мандатне розмежування доступу».
// ============================================================================

namespace AdmKS.Models;

/// <summary>Вид мандатної моделі управління доступом.</summary>
public enum AccessModelKind
{
    /// <summary>Ієрархічна: рівень доступу ≥ мітки конфіденційності.</summary>
    Hierarchical,

    /// <summary>Неієрархічна: рівень доступу = мітці конфіденційності.</summary>
    NonHierarchical,
}

public static class AccessModelKindExtensions
{
    public static string ToDisplayName(this AccessModelKind model) => model switch
    {
        AccessModelKind.Hierarchical => "Ієрархічна (рівень доступу ≥ мітки)",
        AccessModelKind.NonHierarchical => "Неієрархічна (рівень доступу = мітці)",
        _ => model.ToString(),
    };

    /// <summary>Правило моделі у вигляді формули для підказок і звіту.</summary>
    public static string RuleText(this AccessModelKind model) => model switch
    {
        AccessModelKind.Hierarchical => "доступ дозволено, якщо L(користувача) ≥ L(ресурсу)",
        AccessModelKind.NonHierarchical => "доступ дозволено, якщо L(користувача) = L(ресурсу)",
        _ => string.Empty,
    };
}
