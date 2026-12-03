// ============================================================================
// Файл: UI/Common/Dialogs.cs
// Призначення: ДОПОМІЖНІ ФУНКЦІЇ ДЛЯ ВІКОН (щоб не повторювати код).
//
//   • Error / Info / Confirm — стандартні повідомлення та питання «Так/Ні»;
//   • ConfigureDialog, CreateFormLayout, AddRow, CreateButtonRow — розмітка
//     діалогових вікон (підписи, поля, кнопки);
//   • Prompt — вікно введення рядка (ім'я нового користувача);
//   • [Лаб. №2] ChooseLevel — вибір рівня доступу / мітки конфіденційності;
//   • [Лаб. №2] LevelColor, AccessRowColor, CreateLabelBanner — кольори рівнів
//     і смуга з міткою («гриф») у вікнах перегляду документів.
// ============================================================================

using AdmKS.Models;

namespace AdmKS.UI;

/// <summary>
/// Допоміжні методи для повідомлень і типових елементів діалогових вікон.
/// Інтерфейс будується в коді (без дизайнера), тому спільні налаштування винесено сюди.
/// </summary>
internal static class Dialogs
{
    public static void Error(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, "Помилка", MessageBoxButtons.OK, MessageBoxIcon.Error);

    public static void Info(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, AppInfo.WindowTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, AppInfo.WindowTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    /// <summary>Налаштовує форму як невелике модальне діалогове вікно з авторозміром.</summary>
    public static void ConfigureDialog(Form form, string title, Control content)
    {
        form.Text = title;
        form.FormBorderStyle = FormBorderStyle.FixedDialog;
        form.StartPosition = FormStartPosition.CenterParent;
        form.MinimizeBox = false;
        form.MaximizeBox = false;
        form.ShowInTaskbar = false;
        form.AutoSize = true;
        form.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        form.Padding = new Padding(12);

        content.Location = new Point(12, 12);
        form.Controls.Add(content);
    }

    /// <summary>Таблична розкладка «підпис — поле» з авторозміром.</summary>
    public static TableLayoutPanel CreateFormLayout(int columns = 2) => new()
    {
        ColumnCount = columns,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
    };

    /// <summary>Додає рядок «підпис: поле» до табличної розкладки.</summary>
    public static void AddRow(TableLayoutPanel layout, string caption, Control field)
    {
        layout.Controls.Add(new Label
        {
            Text = caption,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 6, 8, 3),
        });
        layout.Controls.Add(field);
    }

    /// <summary>
    /// Рядок кнопок, вирівняний праворуч. Кнопки передаються у візуальному порядку зліва направо.
    /// </summary>
    public static FlowLayoutPanel CreateButtonRow(params Button[] buttons)
    {
        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 10, 0, 0),
        };

        // RightToLeft розміщує першу додану кнопку крайньою праворуч, тому додаємо у зворотному порядку.
        foreach (var button in Enumerable.Reverse(buttons))
        {
            button.AutoSize = true;
            button.MinimumSize = new Size(90, 0);
            panel.Controls.Add(button);
        }
        return panel;
    }

    /// <summary>
    /// [Лаб. №2] Діалог вибору рівня секретності (рівня доступу або мітки конфіденційності).
    /// null — користувач натиснув «Скасувати».
    /// </summary>
    public static SecurityLevel? ChooseLevel(IWin32Window owner, string title, string caption, SecurityLevel? current)
    {
        using var form = new Form();
        var layout = CreateFormLayout(columns: 1);
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
        foreach (var level in SecurityLevels.All)
            combo.Items.Add(new LevelItem(level));
        combo.SelectedIndex = current is { } value ? SecurityLevels.All.ToList().IndexOf(value) : 0;

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel };

        layout.Controls.Add(new Label { Text = caption, AutoSize = true, MaximumSize = new Size(360, 0) });
        layout.Controls.Add(combo);
        layout.Controls.Add(new Label
        {
            Text = "Рівні: Не таємно < Таємно < Цілком таємно < Особливої важливості",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            MaximumSize = new Size(360, 0),
        });
        layout.Controls.Add(CreateButtonRow(ok, cancel));

        ConfigureDialog(form, title, layout);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        return form.ShowDialog(owner) == DialogResult.OK ? ((LevelItem)combo.SelectedItem!).Level : null;
    }

    /// <summary>[Лаб. №3] Діалог вибору користувача (наприклад, власника ресурсу). null — «Скасувати».</summary>
    public static string? ChooseUser(IWin32Window owner, string title, string caption, IReadOnlyList<string> userNames, string? current)
    {
        using var form = new Form();
        var layout = CreateFormLayout(columns: 1);
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
        combo.Items.AddRange([.. userNames]);
        combo.SelectedItem = current ?? userNames.FirstOrDefault();

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel };
        layout.Controls.Add(new Label { Text = caption, AutoSize = true, MaximumSize = new Size(360, 0) });
        layout.Controls.Add(combo);
        layout.Controls.Add(CreateButtonRow(ok, cancel));

        ConfigureDialog(form, title, layout);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        return form.ShowDialog(owner) == DialogResult.OK ? combo.SelectedItem as string : null;
    }

    /// <summary>Елемент списку рівнів: показує назву рівня українською з номером.</summary>
    private sealed record LevelItem(SecurityLevel Level)
    {
        public override string ToString() => $"{Level.Rank()} — {Level.ToDisplayName()}";
    }

    /// <summary>
    /// [Лаб. №2] Колір для рівня секретності: від зеленого (Не таємно) до червоного
    /// (Особливої важливості). Сірий — рівень не призначено.
    /// </summary>
    public static Color LevelColor(SecurityLevel? level) => level switch
    {
        SecurityLevel.Unclassified => Color.FromArgb(46, 125, 50),
        SecurityLevel.Secret => Color.FromArgb(21, 101, 192),
        SecurityLevel.TopSecret => Color.FromArgb(230, 81, 0),
        SecurityLevel.SpecialImportance => Color.FromArgb(183, 28, 28),
        _ => Color.Gray,
    };

    /// <summary>Світлий фон рядка таблиці: дозволено — зелений, заборонено — червоний.</summary>
    public static Color AccessRowColor(bool allowed) =>
        allowed ? Color.FromArgb(232, 245, 233) : Color.FromArgb(255, 235, 238);

    /// <summary>Фон клітинки/рядка за обсягом прав: повний — зелений, читання — жовтий, немає — червоний.</summary>
    public static Color RightsBackColor(AdmKS.Security.AccessRights rights) => rights switch
    {
        AdmKS.Security.AccessRights.Full => Color.FromArgb(232, 245, 233),
        AdmKS.Security.AccessRights.ReadOnly => Color.FromArgb(255, 249, 196),
        AdmKS.Security.AccessRights.OutsideTime => Color.FromArgb(236, 239, 241),
        _ => Color.FromArgb(255, 235, 238),
    };

    /// <summary>Колір тексту за обсягом прав.</summary>
    public static Color RightsForeColor(AdmKS.Security.AccessRights rights) => rights switch
    {
        AdmKS.Security.AccessRights.Full => Color.FromArgb(27, 94, 32),
        AdmKS.Security.AccessRights.ReadOnly => Color.FromArgb(130, 90, 0),
        AdmKS.Security.AccessRights.OutsideTime => Color.FromArgb(84, 110, 122),
        _ => Color.FromArgb(183, 28, 28),
    };

    /// <summary>Текст прав з позначкою: «✔ читання та редагування», «◐ читання», «✖ заборонено».</summary>
    public static string RightsText(AdmKS.Security.RightsDecision decision) => decision.Rights switch
    {
        AdmKS.Security.AccessRights.Full => "✔ " + decision.DisplayName,
        AdmKS.Security.AccessRights.ReadOnly => "◐ " + decision.DisplayName,
        AdmKS.Security.AccessRights.OutsideTime => "⏱ " + decision.DisplayName,
        _ => "✖ " + decision.DisplayName,
    };

    /// <summary>Світлий фон для об'єктів без мітки (потребують уваги адміністратора).</summary>
    public static Color UnlabeledRowColor => Color.FromArgb(255, 248, 225);

    /// <summary>
    /// [Лаб. №3–4] Смуга-заголовок для вікон перегляду за вибраною технологією:
    /// мандатна — гриф (мітка ресурсу); дискреційна — права користувача з матриці
    /// доступу та обмеження за часом; рольова — активні ролі користувача та їхні права.
    /// </summary>
    public static Label CreateAccessBanner(AdmKS.Services.AccessControlService access, Resource resource, string userName, bool readOnly)
    {
        if (access.Technology == AccessControlTechnology.RoleBased)
            return CreateRoleBanner(access, resource, userName, readOnly);
        if (access.Technology != AccessControlTechnology.Discretionary)
            return CreateLabelBanner(resource.FileName, resource.Label, userName, readOnly);

        var entry = resource.FindAclEntry(userName);
        string rights = entry is null ? "немає прав" : entry.Rights.ToShortCode();
        string time = entry?.Time is { } t ? $"   |   {t}" : "";
        return new Label
        {
            Dock = DockStyle.Top,
            Height = 34,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 10, 0),
            BackColor = Color.FromArgb(0, 105, 92),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Text = $"ДИСКРЕЦІЙНИЙ ДОСТУП   |   {resource.FileName}   |   {userName}: {rights}{time}" +
                   (readOnly ? "   |   ЛИШЕ ПЕРЕГЛЯД" : ""),
        };
    }

    /// <summary>
    /// Позначка в заголовку вікна перегляду: мітка «[Таємно]» — лише в мандатній моделі
    /// (в інших технологіях мітки не діють).
    /// </summary>
    public static string TitleTag(AdmKS.Services.AccessControlService access, Resource resource) =>
        access.Technology == AccessControlTechnology.Mandatory ? $" [{resource.Label.ToDisplayName()}]" : "";

    /// <summary>[Лаб. №4] Смуга рольового доступу: активні ролі користувача, що дають права на ресурс.</summary>
    private static Label CreateRoleBanner(AdmKS.Services.AccessControlService access, Resource resource, string userName, bool readOnly)
    {
        var parts = access.GetActiveRoles(userName)
            .Select(role => (role, Rights: access.GetEffectivePermissions(role.Name)
                .Where(p => string.Equals(p.FileName, resource.FileName, StringComparison.OrdinalIgnoreCase))
                .Aggregate(DiscretionaryRight.None, (acc, p) => acc | p.Rights)))
            .Where(x => x.Rights != DiscretionaryRight.None)
            .Select(x => $"{x.role.Name} ({x.Rights.ToShortCode()})")
            .ToList();
        return new Label
        {
            Dock = DockStyle.Top,
            Height = 34,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 10, 0),
            BackColor = Color.FromArgb(94, 53, 177),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Text = $"РОЛЬОВИЙ ДОСТУП   |   {resource.FileName}   |   {userName}: " +
                   (parts.Count == 0 ? "немає активних ролей" : string.Join(", ", parts)) +
                   (readOnly ? "   |   ЛИШЕ ПЕРЕГЛЯД" : ""),
        };
    }

    /// <summary>
    /// [Лаб. №2] Кольорова смуга-заголовок з міткою конфіденційності для вікон перегляду
    /// документів (як «гриф» на друкованому документі).
    /// </summary>
    public static Label CreateLabelBanner(string fileName, SecurityLevel? label, string userName, bool readOnly = false)
    {
        string mode = readOnly ? "   |   ЛИШЕ ЧИТАННЯ" : "";
        return new Label
        {
            Dock = DockStyle.Top,
            Height = 34,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 10, 0),
            BackColor = LevelColor(label),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
            Text = $"{label.ToDisplayName().ToUpperInvariant()}   |   {fileName}   |   користувач: {userName}{mode}",
        };
    }

    /// <summary>Простий діалог введення рядка. null — користувач натиснув «Скасувати».</summary>
    public static string? Prompt(IWin32Window owner, string title, string caption)
    {
        using var form = new Form();
        var layout = CreateFormLayout(columns: 1);
        var input = new TextBox { Width = 320 };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel };

        layout.Controls.Add(new Label { Text = caption, AutoSize = true });
        layout.Controls.Add(input);
        layout.Controls.Add(CreateButtonRow(ok, cancel));

        ConfigureDialog(form, title, layout);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        return form.ShowDialog(owner) == DialogResult.OK ? input.Text.Trim() : null;
    }
}
