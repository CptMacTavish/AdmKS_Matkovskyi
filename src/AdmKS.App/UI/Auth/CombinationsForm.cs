// ============================================================================
// Файл: UI/Auth/CombinationsForm.cs
// Призначення: ВІКНО ДОСЛІДЖЕННЯ (завдання 1) — калькулятор кількості паролів.
//
//   • вибір наборів символів, довжини паролю і швидкості перебору;
//   • таблиця для всіх 15 комбінацій наборів при заданій довжині;
//   • таблиця залежності від довжини (1 … L) для обраних наборів.
// Формули — у Security/PasswordCombinations.cs.
// ============================================================================

using AdmKS.Security;

namespace AdmKS.UI;

/// <summary>
/// Калькулятор кількості можливих паролів — для дослідження впливу
/// кількості наборів символів і довжини паролю на стійкість до перебору (завдання 1).
/// </summary>
public sealed class CombinationsForm : Form
{
    private readonly Dictionary<CharacterSet, CheckBox> _setChecks = [];
    private readonly CheckBox _caseSensitiveCheck = new() { Text = "Враховувати регістр літер (великі + малі)", AutoSize = true, Checked = true };
    private readonly NumericUpDown _lengthInput = new() { Minimum = 1, Maximum = 64, Value = 8, Width = 70 };
    private readonly NumericUpDown _speedInput = new()
    {
        Minimum = 1,
        Maximum = 1_000_000_000_000_000m,
        Value = 1_000_000_000m,   // 10^9 паролів/с — умовна швидкість перебору
        Increment = 1_000_000m,
        ThousandsSeparator = true,
        Width = 200,
    };

    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = SystemColors.Window,
    };

    public CombinationsForm()
    {
        Text = $"Дослідження кількості комбінацій паролів — {AppInfo.WindowTitle}";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(1000, 600);
        MinimumSize = new Size(800, 450);

        // --- Вибір наборів символів ---
        var setsPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Top, Padding = new Padding(0, 6, 0, 0) };
        setsPanel.Controls.Add(CreateCaption("Набори символів:"));
        foreach (var set in CharacterSets.All)
        {
            var check = new CheckBox { AutoSize = true, Checked = set.Kind == CharacterSetKind.Digits, Tag = set };
            _setChecks[set] = check;
            setsPanel.Controls.Add(check);
        }
        setsPanel.Controls.Add(_caseSensitiveCheck);
        _caseSensitiveCheck.CheckedChanged += (_, _) => UpdateSetCaptions();
        UpdateSetCaptions();

        // --- Параметри ---
        var paramsPanel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 6, 0, 0) };
        paramsPanel.Controls.Add(CreateCaption("Довжина паролю L:"));
        paramsPanel.Controls.Add(_lengthInput);
        paramsPanel.Controls.Add(CreateCaption("    Швидкість перебору, паролів/с:"));
        paramsPanel.Controls.Add(_speedInput);
        paramsPanel.SetFlowBreak(_speedInput, true); // кнопки — окремим рядком

        var byLengthButton = new Button { Text = "Залежність від довжини (1…L)", AutoSize = true };
        var bySetsButton = new Button { Text = "Усі комбінації наборів (довжина L)", AutoSize = true };
        byLengthButton.Click += (_, _) => BuildByLength();
        bySetsButton.Click += (_, _) => BuildBySets();
        paramsPanel.Controls.Add(byLengthButton);
        paramsPanel.Controls.Add(bySetsButton);

        var formulaLabel = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(4, 6, 4, 6),
            Text = "N = A^L, де A — потужність алфавіту (сума потужностей обраних наборів), L — довжина паролю.   " +
                   "H = L·log₂A — ентропія (біт).\n" +
                   "«Кожен набір ≥ 1» — паролі, де КОЖЕН обраний набір використано хоча б раз (формула включень-виключень).",
        };

        _grid.Columns.Add("Sets", "Набори символів");
        _grid.Columns.Add("A", "A");
        _grid.Columns.Add("L", "L");
        _grid.Columns.Add("N", "N = A^L");
        _grid.Columns.Add("NStrict", "N (кожен набір ≥ 1)");
        _grid.Columns.Add("Entropy", "Ентропія, біт");
        _grid.Columns.Add("Time", "Час повного перебору");
        _grid.Columns["Sets"]!.FillWeight = 180;
        _grid.Columns["A"]!.FillWeight = 40;
        _grid.Columns["L"]!.FillWeight = 40;

        // Dock: спочатку Fill, потім верхні панелі у зворотному порядку відображення.
        Controls.Add(_grid);
        Controls.Add(formulaLabel);
        Controls.Add(paramsPanel);
        Controls.Add(setsPanel);

        // Одразу показуємо порівняння всіх комбінацій наборів для L = 8.
        BuildBySets();
    }

    private bool CaseSensitive => _caseSensitiveCheck.Checked;
    private int Length => (int)_lengthInput.Value;
    private double Speed => (double)_speedInput.Value;

    private static Label CreateCaption(string text) =>
        new() { Text = text, AutoSize = true, Margin = new Padding(3, 7, 3, 3) };

    /// <summary>Показує біля кожного набору його потужність з урахуванням регістру.</summary>
    private void UpdateSetCaptions()
    {
        foreach (var (set, check) in _setChecks)
            check.Text = $"{set.Name} ({set.GetSize(CaseSensitive)})";
    }

    private List<CharacterSet> SelectedSets() =>
        _setChecks.Where(p => p.Value.Checked).Select(p => p.Key).ToList();

    /// <summary>Вплив довжини: обрані набори, L = 1…L.</summary>
    private void BuildByLength()
    {
        var sets = SelectedSets();
        if (sets.Count == 0)
        {
            Dialogs.Error(this, "Оберіть хоча б один набір символів.");
            return;
        }

        _grid.Rows.Clear();
        for (int length = 1; length <= Length; length++)
            AddRow(sets, length);
    }

    /// <summary>Вплив кількості наборів: усі 15 непорожніх комбінацій із 4 наборів при фіксованій L.</summary>
    private void BuildBySets()
    {
        var all = CharacterSets.All;

        // Перебір підмножин бітовою маскою; сортування — спочатку 1 набір, потім 2, 3, 4.
        var subsets = Enumerable.Range(1, (1 << all.Count) - 1)
            .Select(mask => all.Where((_, i) => (mask & (1 << i)) != 0).ToList())
            .OrderBy(s => s.Count);

        _grid.Rows.Clear();
        foreach (var sets in subsets)
            AddRow(sets, Length);
    }

    private void AddRow(IReadOnlyList<CharacterSet> sets, int length)
    {
        int[] sizes = sets.Select(s => s.GetSize(CaseSensitive)).ToArray();
        int alphabet = sizes.Sum();

        var count = PasswordCombinations.Count(alphabet, length);
        var strictCount = PasswordCombinations.CountUsingEachSet(sizes, length);

        _grid.Rows.Add(
            string.Join(" + ", sets.Select(s => s.ShortName)),
            alphabet,
            length,
            PasswordCombinations.Format(count),
            PasswordCombinations.Format(strictCount),
            PasswordCombinations.EntropyBits(alphabet, length).ToString("F1"),
            PasswordCombinations.FormatDuration(PasswordCombinations.BruteForceSeconds(count, Speed)));
    }
}
