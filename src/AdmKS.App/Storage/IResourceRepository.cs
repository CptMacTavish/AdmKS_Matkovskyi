// ============================================================================
// Файл: Storage/IResourceRepository.cs
// Призначення: «ДОГОВІР» ДЛЯ БАЗИ РЕСУРСІВ (Лаб. №2) — перелік операцій, які
// має вміти сховище міток конфіденційності файлів каталогу Data:
// отримати всі ресурси, знайти, додати, зберегти зміни, прочитати/змінити
// вид мандатної моделі та [Лаб. №3] технологію розмежування доступу.
//
// Сам по собі нічого не робить. Реалізація — у JsonResourceRepository.cs.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.Storage;

/// <summary>Абстракція сховища ресурсів та налаштувань мандатної моделі.</summary>
public interface IResourceRepository
{
    /// <summary>Шлях до файлу бази ресурсів (для показу у вікнах).</summary>
    string Location { get; }

    /// <summary>Вид мандатної моделі (ієрархічна / неієрархічна).</summary>
    AccessModelKind AccessModel { get; }

    /// <summary>Змінює вид моделі та зберігає налаштування.</summary>
    void SetAccessModel(AccessModelKind model);

    /// <summary>[Лаб. №3] Технологія розмежування доступу (мандатне / дискреційне / рольове).</summary>
    AccessControlTechnology Technology { get; }

    /// <summary>[Лаб. №3] Змінює технологію розмежування доступу та зберігає налаштування.</summary>
    void SetTechnology(AccessControlTechnology technology);

    IReadOnlyList<Resource> GetAll();

    /// <summary>Пошук за іменем файлу без урахування регістру. null — ресурс не зареєстровано.</summary>
    Resource? Find(string fileName);

    void Add(Resource resource);

    /// <summary>Зберігає зміни існуючого ресурсу (наприклад, нову мітку).</summary>
    void Update(Resource resource);
}
