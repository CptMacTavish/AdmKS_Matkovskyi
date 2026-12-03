// ============================================================================
// Файл: Schemes/SchemeResources.cs
// Призначення: П'ЯТЬ РЕСУРСІВ КАТАЛОГУ Data, для яких спроєктовано схеми доступу
// (Лаб. №2–4), і їхній порядок у таблицях та матрицях:
// Document_1.txt, Document_2.txt, Sample_Program.exe, Image.png, Document_3.txt.
// Нові ресурси, додані пізніше, показуються після них (за абеткою).
// ============================================================================

namespace AdmKS;

/// <summary>Ресурси спроєктованих схем і порядок їх показу.</summary>
public static class SchemeResources
{
    /// <summary>Ресурси в порядку матриці доступу.</summary>
    public static readonly IReadOnlyList<string> Files =
        ["Document_1.txt", "Document_2.txt", "Sample_Program.exe", "Image.png", "Document_3.txt"];

    /// <summary>Позиція ресурсу в матриці (нові ресурси — у кінці).</summary>
    public static int OrderOf(string fileName)
    {
        for (int i = 0; i < Files.Count; i++)
            if (string.Equals(Files[i], fileName, StringComparison.OrdinalIgnoreCase))
                return i;
        return int.MaxValue;
    }
}
