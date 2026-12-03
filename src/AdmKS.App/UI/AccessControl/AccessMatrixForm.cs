// ============================================================================
// Файл: UI/AccessControl/AccessMatrixForm.cs
// Призначення: ВІКНО «МАТРИЦЯ ДОСТУПУ ТА ПЕРЕВІРКА ПРАВИЛ» (Лаб. №2, п. 4–5).
// Доступне лише адміністраторам.
//
//   • вкладка «Матриця доступу» — таблиця «користувачі × ресурси»:
//     «читання та редагування» (або «виконання» для .exe) — повний доступ,
//     «читання» — рівень на один нижчий за мітку, «заборонено» (підказка — причина);
//   • вкладка «Перевірка правил» — кнопка «Запустити перевірку» виконує
//     AccessVerifier.RunAll(): реальні спроби доступу кожного користувача
//     до кожного ресурсу + перевірки цілісності і захисту міток;
//     підсумок: скільки перевірок пройдено / провалено / попереджень;
//   • вкладка «Журнал звернень» — усі звернення поточного сеансу
//     (хто, до чого, яка операція, дозволено чи ні, причина).
// [Лаб. №3] При дискреційній технології матриця показує права r / w / e з
// обмеженнями за часом і їхню дію «зараз»; поле «Стан на момент» дозволяє
// подивитися, які права діятимуть в інший день і час (без доступу до файлів).
// [Лаб. №4] При рольовій технології рядок матриці містить ролі користувача,
// клітинка — об'єднання привілеїв ролей, активних у вибраний момент.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>Матриця доступу, автоматична перевірка правил і журнал звернень.</summary>
public sealed class AccessMatrixForm : Form
{
    private readonly AccessControlService _access;
    private readonly AccessVerifier _verifier;

    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly Label _matrixInfo = new() { Dock = DockStyle.Top, Height = 30, Padding = new Padding(6, 8, 6, 0) };
    private readonly DataGridView _matrixGrid = CreateGrid();
    private readonly Label _summaryLabel = new() { Dock = DockStyle.Top, Height = 30, Padding = new Padding(6, 8, 6, 0), Font = new Font("Segoe UI", 9.5F, FontStyle.Bold) };
    private readonly DataGridView _checksGrid = CreateGrid();
    private readonly CheckBox _onlyProblemsCheck = new() { Text = "Показати лише помилки та попередження", AutoSize = true, Margin = new Padding(12, 8, 3, 3) };
    private readonly DataGridView _logGrid = CreateGrid();
    private VerificationReport? _report;

    // [Лаб. №3] Момент часу, на який будується матриця дискреційної моделі.
    private readonly DateTimePicker _momentPicker = new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "ddd dd.MM.yyyy  HH:mm",
        Width = 190,
    };
    private readonly FlowLayoutPanel _momentPanel = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4, 4, 4, 0), WrapContents = false };

    public AccessMatrixForm(AccessControlService access)
    {
        _access = access;
        _verifier = new AccessVerifier(access);

        Text = $"Матриця доступу та перевірка правил — {AppInfo.WindowTitle}";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(1200, 580);
        MinimumSize = new Size(820, 400);

        // --- Матриця доступу ---
        _matrixGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _matrixGrid.ShowCellToolTips = true;
        _matrixGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _matrixGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _momentPicker.Value = access.Clock();
        _momentPicker.ValueChanged += (_, _) => RefreshMatrix(_momentPicker.Value);
        var nowButton = new Button { Text = "Зараз", AutoSize = true };
        nowButton.Click += (_, _) => _momentPicker.Value = access.Clock();
        _momentPanel.Controls.Add(new Label { Text = "Стан на момент:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        _momentPanel.Controls.Add(_momentPicker);
        _momentPanel.Controls.Add(nowButton);
        // Стан «на момент часу» має сенс там, де є обмеження за часом (Лаб. №3–4).
        _momentPanel.Visible = access.Technology != AccessControlTechnology.Mandatory;

        var matrixPage = new TabPage("Матриця доступу");
        matrixPage.Controls.Add(_matrixGrid);
        matrixPage.Controls.Add(_matrixInfo);
        matrixPage.Controls.Add(_momentPanel);

        // --- Перевірка правил ---
        _checksGrid.Columns.Add("Group", "Група перевірок");
        _checksGrid.Columns.Add("Subject", "Суб'єкт (рівень)");
        _checksGrid.Columns.Add("Object", "Об'єкт (мітка)");
        _checksGrid.Columns.Add("Operation", "Операція");
        _checksGrid.Columns.Add("Expected", "Очікувано");
        _checksGrid.Columns.Add("Actual", "Фактично");
        _checksGrid.Columns.Add("Status", "Результат");
        _checksGrid.Columns["Group"]!.FillWeight = 75;
        _checksGrid.Columns["Subject"]!.FillWeight = 115;
        _checksGrid.Columns["Object"]!.FillWeight = 125;
        _checksGrid.Columns["Object"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _checksGrid.Columns["Actual"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _checksGrid.Columns["Operation"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _checksGrid.Columns["Subject"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _checksGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _checksGrid.Columns["Actual"]!.FillWeight = 120;
        _checksGrid.Columns["Status"]!.FillWeight = 55;

        var runButton = new Button { Text = "Запустити перевірку", AutoSize = true };
        runButton.Click += (_, _) => RunVerification();
        _onlyProblemsCheck.CheckedChanged += (_, _) => ShowReport();
        var checksTop = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
        checksTop.Controls.Add(runButton);
        checksTop.Controls.Add(_onlyProblemsCheck);

        var checksPage = new TabPage("Перевірка правил");
        checksPage.Controls.Add(_checksGrid);
        checksPage.Controls.Add(_summaryLabel);
        checksPage.Controls.Add(checksTop);
        _summaryLabel.Text = "Натисніть «Запустити перевірку».";

        // --- Журнал звернень ---
        _logGrid.Columns.Add("Time", "Час");
        _logGrid.Columns.Add("User", "Користувач");
        _logGrid.Columns.Add("Target", "Ресурс / об'єкт");
        _logGrid.Columns.Add("Operation", "Операція");
        _logGrid.Columns.Add("Result", "Результат");
        _logGrid.Columns.Add("Reason", "Причина");
        _logGrid.Columns.Add("Source", "Джерело");
        _logGrid.Columns["Time"]!.FillWeight = 55;
        _logGrid.Columns["Reason"]!.FillWeight = 230;
        _logGrid.Columns["Reason"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _logGrid.Columns["Operation"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _logGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _logGrid.Columns["Source"]!.FillWeight = 55;
        var logPage = new TabPage("Журнал звернень");
        logPage.Controls.Add(_logGrid);
        // Поле лише для читання замість Label: довгий шлях не переноситься і його можна скопіювати.
        logPage.Controls.Add(new TextBox
        {
            Dock = DockStyle.Top,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = SystemColors.Control,
            ForeColor = SystemColors.GrayText,
            TabStop = false,
            Text = $"Звернення поточного сеансу (найновіші — зверху). Повний журнал: {access.AuditLog.Location}",
        });

        _tabs.TabPages.AddRange([matrixPage, checksPage, logPage]);
        _tabs.SelectedIndexChanged += (_, _) => { if (_tabs.SelectedIndex == 2) RefreshLog(); };

        var closeButton = new Button { Text = "Закрити", DialogResult = DialogResult.Cancel };
        var bottom = Dialogs.CreateButtonRow(closeButton);
        bottom.Dock = DockStyle.Bottom;
        bottom.Padding = new Padding(8);
        CancelButton = closeButton;

        Controls.Add(_tabs);
        Controls.Add(bottom);

        RefreshMatrix();
    }

    /// <summary>Вкладки (для демонстрації).</summary>
    public TabControl Tabs => _tabs;

    /// <summary>[Лаб. №3] Показати матрицю на вказаний момент часу (дискреційна модель).</summary>
    public void ShowMoment(DateTime moment) => _momentPicker.Value = moment;

    /// <summary>Фільтр «лише помилки та попередження».</summary>
    public CheckBox OnlyProblemsCheck => _onlyProblemsCheck;

    private static DataGridView CreateGrid() => new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = SystemColors.Window,
    };

    /// <summary>
    /// Будує матрицю доступу «користувачі × ресурси».
    /// [Лаб. №3] <paramref name="moment"/> — момент для дискреційної моделі (null — зараз).
    /// </summary>
    public void RefreshMatrix(DateTime? moment = null)
    {
        var matrix = _verifier.BuildMatrix(moment);
        bool discretionary = matrix.Technology == AccessControlTechnology.Discretionary;
        bool roleBased = matrix.Technology == AccessControlTechnology.RoleBased;
        _matrixInfo.Text = matrix.Technology switch
        {
            AccessControlTechnology.Discretionary =>
                $"Дискреційна модель, стан на {TimeRestriction.MomentText(matrix.Moment)}.   ✔ — права діють,  " +
                "◐ — лише перегляд,  ⏱ — права є, але зараз поза дозволеним часом,  ✖ — прав немає. Причина — у підказці.",
            AccessControlTechnology.RoleBased =>
                $"Рольова модель, стан на {TimeRestriction.MomentText(matrix.Moment)}.   ✔ — привілеї активних ролей,  " +
                "◐ — лише перегляд,  ⏱ — привілеї є, але роль зараз неактивна,  ✖ — жодна роль не дає прав. Причина — у підказці.",
            _ =>
                $"Модель: {matrix.Model.ToDisplayName()}.   ✔ — повний доступ (читання та редагування; .exe: виконання),  " +
                "◐ — лише читання (рівень на один нижчий за мітку),  ✖ — заборонено. Причина — у підказці клітинки.",
        };

        _matrixGrid.Rows.Clear();
        _matrixGrid.Columns.Clear();
        _matrixGrid.Columns.Add("User", discretionary ? "Суб'єкт \\ об'єкт" : roleBased ? "Користувач (ролі)" : "Користувач (рівень доступу)");
        _matrixGrid.Columns[0].FillWeight = discretionary ? 120 : roleBased ? 150 : 200;
        foreach (var resource in matrix.Resources)
        {
            int c = _matrixGrid.Columns.Add(resource.FileName, matrix.Technology switch
            {
                AccessControlTechnology.Discretionary => $"{resource.FileName}\nвласник: {resource.Owner ?? "—"}",
                AccessControlTechnology.RoleBased => $"{resource.FileName}\n{resource.Kind.ToDisplayName().ToLowerInvariant()}",
                _ => $"{resource.FileName}\n[{resource.Label.ToDisplayName()}]",
            });
            _matrixGrid.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _matrixGrid.Columns[c].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
        _matrixGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        _matrixGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;

        for (int u = 0; u < matrix.Users.Count; u++)
        {
            var user = matrix.Users[u];
            int rowIndex = _matrixGrid.Rows.Add();
            var row = _matrixGrid.Rows[rowIndex];
            row.Cells[0].Value = discretionary ? user.UserName
                : roleBased ? $"{user.UserName}\n[{RolesText(user.UserName)}]"
                : $"{user.UserName} [{user.Clearance.ToDisplayName()}]";
            row.Cells[0].Style.ForeColor = discretionary || roleBased ? SystemColors.ControlText : Dialogs.LevelColor(user.Clearance);
            row.Cells[0].Style.Font = new Font(_matrixGrid.Font, FontStyle.Bold);

            for (int r = 0; r < matrix.Resources.Count; r++)
            {
                var decision = matrix.Cells[u, r];
                var cell = row.Cells[r + 1];
                // «читання та редагування» / «читання» / «виконання» / «заборонено».
                cell.Value = Dialogs.RightsText(decision);
                cell.ToolTipText = decision.Reason;
                cell.Style.BackColor = Dialogs.RightsBackColor(decision.Rights);
                cell.Style.ForeColor = Dialogs.RightsForeColor(decision.Rights);
            }
        }
        _matrixGrid.ClearSelection();
    }

    /// <summary>[Лаб. №4] Ролі користувача для рядка матриці.</summary>
    private string RolesText(string userName) =>
        _access.GetUserRoles(userName) is { Count: > 0 } roles ? string.Join(", ", roles.Select(r => r.Name)) : "без ролі";

    /// <summary>Запускає автоматичну перевірку правил і показує результат.</summary>
    public void RunVerification()
    {
        UseWaitCursor = true;
        try
        {
            _report = _verifier.RunAll();
        }
        finally
        {
            UseWaitCursor = false;
        }

        ShowReport();
        RefreshMatrix();
        _tabs.SelectedIndex = 1;
    }

    private void ShowReport()
    {
        if (_report is null)
            return;

        _summaryLabel.Text =
            $"Перевірок: {_report.Checks.Count}   |   пройдено: {_report.Passed}   |   провалено: {_report.Failed}   |   " +
            $"попереджень: {_report.Warnings}   →   " +
            (_report.Success ? "ПРАВИЛА КОРЕКТНІ ТА ДІЄВІ" : "ВИЯВЛЕНО ПОРУШЕННЯ ПРАВИЛ");
        _summaryLabel.ForeColor = _report.Success ? Color.FromArgb(27, 94, 32) : Color.FromArgb(183, 28, 28);

        // [Лаб. №3–4] Заголовки стовпців залежать від технології.
        (_checksGrid.Columns["Subject"]!.HeaderText, _checksGrid.Columns["Object"]!.HeaderText) = _access.Technology switch
        {
            AccessControlTechnology.Discretionary => ("Суб'єкт", "Об'єкт (права в матриці)"),
            AccessControlTechnology.RoleBased => ("Суб'єкт / роль (ролі)", "Об'єкт (привілеї ролей)"),
            _ => ("Суб'єкт (рівень)", "Об'єкт (мітка)"),
        };

        _checksGrid.Rows.Clear();
        foreach (var check in _report.Checks)
        {
            if (_onlyProblemsCheck.Checked && check.Status == CheckStatus.Passed)
                continue;

            int i = _checksGrid.Rows.Add(check.Group, check.Subject, check.Object, check.Operation,
                check.Expected, check.Actual, StatusText(check.Status));
            _checksGrid.Rows[i].DefaultCellStyle.BackColor = check.Status switch
            {
                CheckStatus.Passed => Dialogs.AccessRowColor(true),
                CheckStatus.Failed => Dialogs.AccessRowColor(false),
                _ => Dialogs.UnlabeledRowColor,
            };
        }
    }

    private static string StatusText(CheckStatus status) => status switch
    {
        CheckStatus.Passed => "✔ пройдено",
        CheckStatus.Failed => "✖ ПОМИЛКА",
        _ => "⚠ попередження",
    };

    /// <summary>Показує журнал звернень поточного сеансу (найновіші — зверху).</summary>
    public void RefreshLog()
    {
        _logGrid.Rows.Clear();
        foreach (var entry in _access.AuditLog.Entries.Reverse())
        {
            int i = _logGrid.Rows.Add(entry.Time.ToString("HH:mm:ss"), entry.UserName, entry.Target, entry.Operation,
                entry.Allowed ? "ДОЗВОЛЕНО" : "ЗАБОРОНЕНО", entry.Reason, entry.Source);
            _logGrid.Rows[i].Cells["Result"].Style.ForeColor = entry.Allowed ? Color.FromArgb(27, 94, 32) : Color.FromArgb(183, 28, 28);
            _logGrid.Rows[i].Cells["Result"].Style.Font = new Font(_logGrid.Font, FontStyle.Bold);
        }
    }
}
