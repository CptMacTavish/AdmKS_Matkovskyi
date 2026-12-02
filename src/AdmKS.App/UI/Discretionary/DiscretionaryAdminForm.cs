// ============================================================================
// Файл: UI/Discretionary/DiscretionaryAdminForm.cs
// Призначення: ВІКНО «ДИСКРЕЦІЙНЕ РОЗМЕЖУВАННЯ ДОСТУПУ» — налаштування матриці
// доступу (Лаб. №3, п. 3–4).
//
// Відкривають адміністратор (усі ресурси) і власники ресурсів (лише свої ресурси).
//   • угорі — кнопка «Застосувати спроєктовану матрицю» (DiscretionaryScheme.cs,
//     лише адміністратор);
//   • вкладка «Матриця доступу» — таблиця «користувачі × ресурси»; у комірці —
//     права r / w / e та обмеження за часом; подвійне клацання — змінити права;
//   • вкладка «Списки доступу ресурсів» — стовпці матриці: для вибраного ресурсу
//     видно власника і всіх користувачів з їхніми правами; кнопки «Надати / змінити
//     права», «Відкликати права», «Змінити власника», «Додати ресурс», «Знайти нові файли»;
//   • вкладка «Списки повноважень користувачів» — рядки матриці: для вибраного
//     користувача видно всі ресурси, на які в нього є права (сюди ж переходить
//     вікно «База даних користувачів» після додавання нового користувача).
// Усі зміни виконує AccessControlService, який ще раз перевіряє повноваження.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>Керування матрицею доступу дискреційної моделі.</summary>
public sealed class DiscretionaryAdminForm : Form
{
    private readonly AccessControlService _access;
    private readonly string _actor;
    private readonly bool _isAdmin;

    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly DataGridView _matrixGrid = CreateGrid();
    private readonly DataGridView _resourcesGrid = CreateGrid();
    private readonly DataGridView _aclGrid = CreateGrid();
    private readonly DataGridView _usersGrid = CreateGrid();
    private readonly DataGridView _capabilitiesGrid = CreateGrid();

    public DiscretionaryAdminForm(AccessControlService access, User actor)
    {
        _access = access;
        _actor = actor.UserName;
        _isAdmin = actor.IsAdmin;

        Text = $"Дискреційне розмежування доступу — {AppInfo.WindowTitle}";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(1180, 540);
        MinimumSize = new Size(860, 420);

        // --- Верхня панель ---
        var applySchemeButton = new Button { Text = "Застосувати спроєктовану матрицю", AutoSize = true, Enabled = _isAdmin };
        applySchemeButton.Click += (_, _) => ApplyScheme();
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 4), WrapContents = false };
        top.Controls.Add(applySchemeButton);
        top.Controls.Add(new Label
        {
            Text = _isAdmin
                ? $"Адміністратор: {_actor} — може змінювати права на будь-який ресурс і призначати власників."
                : $"Користувач: {_actor} — керує правами лише на власні ресурси.",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(12, 7, 3, 3),
        });

        // --- Вкладка «Матриця доступу» ---
        _matrixGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _matrixGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _matrixGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _matrixGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _matrixGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        _matrixGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex > 0) EditMatrixCell(); };
        var editCellButton = new Button { Text = "Змінити права в комірці…" };
        editCellButton.Click += (_, _) => EditMatrixCell();
        var matrixPage = new TabPage("Матриця доступу");
        matrixPage.Controls.Add(_matrixGrid);
        matrixPage.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Padding = new Padding(6, 5, 6, 0),
            Text = "Рядки — суб'єкти (користувачі), стовпці — об'єкти (ресурси). r — перегляд, w — редагування і збереження, " +
                   "e — виконання; під правами — обмеження за часом. Подвійне клацання — змінити права.",
        });
        matrixPage.Controls.Add(BottomRow(editCellButton));

        // --- Вкладка «Списки доступу ресурсів» ---
        _resourcesGrid.Columns.Add("File", "Ресурс (об'єкт)");
        _resourcesGrid.Columns.Add("Kind", "Тип");
        _resourcesGrid.Columns.Add("Owner", "Власник");
        _resourcesGrid.SelectionChanged += (_, _) => RefreshAcl();
        _aclGrid.Columns.Add("User", "Користувач (суб'єкт)");
        _aclGrid.Columns.Add("Rights", "Права");
        _aclGrid.Columns.Add("Time", "Обмеження за часом");
        _aclGrid.Columns.Add("GrantedBy", "Надав");
        _aclGrid.Columns.Add("GrantedAt", "Коли");
        _aclGrid.Columns["Rights"]!.FillWeight = 140;
        _aclGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) GrantFromResourceTab(); };

        var grantButton = new Button { Text = "Надати / змінити права…" };
        var revokeButton = new Button { Text = "Відкликати права" };
        var ownerButton = new Button { Text = "Змінити власника…", Enabled = _isAdmin };
        var addResourceButton = new Button { Text = "Додати ресурс…", Enabled = _isAdmin };
        var syncButton = new Button { Text = "Знайти нові файли в Data", Enabled = _isAdmin };
        grantButton.Click += (_, _) => GrantFromResourceTab();
        revokeButton.Click += (_, _) => RevokeFromResourceTab();
        ownerButton.Click += (_, _) => ChangeOwner();
        addResourceButton.Click += (_, _) => AddResource();
        syncButton.Click += (_, _) => Synchronize();

        var resourcesSplit = new SplitContainer { Dock = DockStyle.Fill };
        resourcesSplit.Panel1.Controls.Add(_resourcesGrid);
        resourcesSplit.Panel2.Controls.Add(_aclGrid);
        var resourcesPage = new TabPage("Списки доступу ресурсів");
        resourcesPage.Controls.Add(resourcesSplit);
        resourcesPage.Controls.Add(BottomRow(grantButton, revokeButton, ownerButton, addResourceButton, syncButton));

        // --- Вкладка «Списки повноважень користувачів» ---
        _usersGrid.Columns.Add("User", "Користувач (суб'єкт)");
        _usersGrid.Columns.Add("Role", "Роль");
        _usersGrid.Columns.Add("Count", "Ресурсів з правами");
        _usersGrid.SelectionChanged += (_, _) => RefreshCapabilities();
        _capabilitiesGrid.Columns.Add("File", "Ресурс (об'єкт)");
        _capabilitiesGrid.Columns.Add("Owner", "Власник");
        _capabilitiesGrid.Columns.Add("Rights", "Права");
        _capabilitiesGrid.Columns.Add("Time", "Обмеження за часом");
        _capabilitiesGrid.Columns["Rights"]!.FillWeight = 140;
        _capabilitiesGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) GrantFromUserTab(); };

        var grantUserButton = new Button { Text = "Надати / змінити права…" };
        var revokeUserButton = new Button { Text = "Відкликати права" };
        grantUserButton.Click += (_, _) => GrantFromUserTab();
        revokeUserButton.Click += (_, _) => RevokeFromUserTab();

        var usersSplit = new SplitContainer { Dock = DockStyle.Fill };
        usersSplit.Panel1.Controls.Add(_usersGrid);
        usersSplit.Panel2.Controls.Add(_capabilitiesGrid);
        var usersPage = new TabPage("Списки повноважень користувачів");
        usersPage.Controls.Add(usersSplit);
        usersPage.Controls.Add(BottomRow(grantUserButton, revokeUserButton));

        _tabs.TabPages.AddRange([matrixPage, resourcesPage, usersPage]);

        var closeButton = new Button { Text = "Закрити", DialogResult = DialogResult.Cancel };
        var bottom = Dialogs.CreateButtonRow(closeButton);
        bottom.Dock = DockStyle.Bottom;
        bottom.Padding = new Padding(8);
        CancelButton = closeButton;

        Controls.Add(_tabs);
        Controls.Add(top);
        Controls.Add(bottom);

        // Розділювач ставиться після того, як вікно отримало розмір (інакше права панель вузька).
        Load += (_, _) =>
        {
            resourcesSplit.SplitterDistance = 380;
            usersSplit.SplitterDistance = 380;
        };

        _access.SynchronizeWithDataDirectory();
        RefreshAll();
    }

    /// <summary>Вкладки (для демонстрації).</summary>
    public TabControl Tabs => _tabs;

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

    private static FlowLayoutPanel BottomRow(params Button[] buttons)
    {
        var row = Dialogs.CreateButtonRow(buttons);
        row.Dock = DockStyle.Bottom;
        row.FlowDirection = FlowDirection.LeftToRight;
        row.Padding = new Padding(4);
        var controls = row.Controls.Cast<Control>().Reverse().ToList();
        row.Controls.Clear();
        row.Controls.AddRange(controls.ToArray());
        return row;
    }

    /// <summary>Ресурси, правами на які може керувати поточний користувач (адміністратор — усі).</summary>
    private List<Resource> Resources() =>
        _access.GetManageableResources(_actor)
            .OrderBy(r => DiscretionaryScheme.Owners.Keys.ToList().IndexOf(r.FileName) is var i and >= 0 ? i : int.MaxValue)
            .ThenBy(r => r.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string CellText(AclEntry? entry) =>
        entry is null ? "–" : entry.Rights.ToShortCode() + (entry.Time is { } t ? $"\n{t}" : "");

    /// <summary>Перечитує всі таблиці.</summary>
    public void RefreshAll()
    {
        RefreshMatrix();

        string? selectedResource = _resourcesGrid.CurrentRow?.Cells[0].Value as string;
        _resourcesGrid.Rows.Clear();
        foreach (var resource in Resources())
        {
            int i = _resourcesGrid.Rows.Add(resource.FileName, resource.Kind.ToDisplayName(), resource.Owner ?? "— не призначено —");
            if (resource.Owner is null)
                _resourcesGrid.Rows[i].DefaultCellStyle.BackColor = Dialogs.UnlabeledRowColor;
            if (resource.FileName == selectedResource)
                _resourcesGrid.CurrentCell = _resourcesGrid.Rows[i].Cells[0];
        }
        RefreshAcl();

        string? selectedUser = _usersGrid.CurrentRow?.Cells[0].Value as string;
        _usersGrid.Rows.Clear();
        foreach (var user in _access.GetUsers())
        {
            int count = Resources().Count(r => r.FindAclEntry(user.UserName) is not null);
            int i = _usersGrid.Rows.Add(user.UserName, user.RoleName, count);
            if (count == 0)
                _usersGrid.Rows[i].DefaultCellStyle.BackColor = Dialogs.UnlabeledRowColor;
            if (user.UserName == selectedUser)
                _usersGrid.CurrentCell = _usersGrid.Rows[i].Cells[0];
        }
        RefreshCapabilities();
    }

    private void RefreshMatrix()
    {
        var resources = Resources();
        _matrixGrid.Rows.Clear();
        _matrixGrid.Columns.Clear();
        _matrixGrid.Columns.Add("User", "Суб'єкт \\ об'єкт");
        _matrixGrid.Columns[0].FillWeight = 110;
        foreach (var resource in resources)
        {
            int c = _matrixGrid.Columns.Add(resource.FileName, $"{resource.FileName}\nвласник: {resource.Owner ?? "—"}");
            _matrixGrid.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _matrixGrid.Columns[c].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }

        foreach (var user in _access.GetUsers())
        {
            int rowIndex = _matrixGrid.Rows.Add();
            var row = _matrixGrid.Rows[rowIndex];
            row.Cells[0].Value = user.UserName;
            row.Cells[0].Style.Font = new Font(_matrixGrid.Font, FontStyle.Bold);
            for (int r = 0; r < resources.Count; r++)
            {
                var entry = resources[r].FindAclEntry(user.UserName);
                var cell = row.Cells[r + 1];
                cell.Value = CellText(entry);
                cell.Style.BackColor = entry is null ? Color.FromArgb(255, 235, 238)
                    : entry.Time is null ? Color.FromArgb(232, 245, 233) : Color.FromArgb(227, 242, 253);
            }
        }
        _matrixGrid.ClearSelection();
    }

    private void RefreshAcl()
    {
        _aclGrid.Rows.Clear();
        if (SelectedResource is not { } resource)
            return;
        foreach (var entry in resource.Acl)
            _aclGrid.Rows.Add(entry.UserName, $"{entry.Rights.ToShortCode()} — {entry.Rights.ToDisplayName()}",
                entry.Time?.ToString() ?? "без обмеження", entry.GrantedBy ?? "—", entry.GrantedAt?.ToString("g") ?? "—");
    }

    private void RefreshCapabilities()
    {
        _capabilitiesGrid.Rows.Clear();
        if (_usersGrid.CurrentRow?.Cells[0].Value is not string userName)
            return;
        foreach (var (resource, entry) in _access.GetCapabilities(userName).Where(c => _access.CanManageAcl(_actor, c.Resource)))
            _capabilitiesGrid.Rows.Add(resource.FileName, resource.Owner ?? "—",
                $"{entry.Rights.ToShortCode()} — {entry.Rights.ToDisplayName()}", entry.Time?.ToString() ?? "без обмеження");
    }

    private Resource? SelectedResource =>
        _resourcesGrid.CurrentRow?.Cells[0].Value is string name ? _access.FindResource(name) : null;

    /// <summary>Вибір ресурсу на вкладці «Списки доступу ресурсів» (для демонстрації).</summary>
    public void SelectResource(string fileName)
    {
        _tabs.SelectedIndex = 1;
        foreach (DataGridViewRow row in _resourcesGrid.Rows)
            if (row.Cells[0].Value as string == fileName) { _resourcesGrid.CurrentCell = row.Cells[0]; break; }
        RefreshAcl();
    }

    /// <summary>Вибір користувача на вкладці «Списки повноважень» (після додавання нового користувача).</summary>
    public void SelectUser(string userName)
    {
        _tabs.SelectedIndex = 2;
        foreach (DataGridViewRow row in _usersGrid.Rows)
            if (row.Cells[0].Value as string == userName) { _usersGrid.CurrentCell = row.Cells[0]; break; }
        RefreshCapabilities();
    }

    // ---------------- Дії ----------------

    private void ApplyScheme()
    {
        if (!Dialogs.Confirm(this, "Призначити власників і права відповідно до спроєктованої матриці доступу?\n" +
                                   "Поточні права на ресурси зі схеми буде перезаписано."))
            return;

        var result = _access.ApplyDiscretionaryScheme(_actor);
        if (result.Success) Dialogs.Info(this, result.Message);
        else Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    /// <summary>Відкриває діалог прав для пари «користувач — ресурс» і зберігає результат.</summary>
    public void EditRights(string? userName, string? fileName)
    {
        var resources = Resources();
        if (resources.Count == 0)
        {
            Dialogs.Info(this, "Немає ресурсів, правами на які ви можете керувати.");
            return;
        }

        var current = fileName is null || userName is null ? null : _access.FindResource(fileName)?.FindAclEntry(userName);
        using var dialog = new AclEntryDialog(_access.GetUsers().Select(u => u.UserName).ToList(), resources, userName, fileName, current);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedUser is null || dialog.SelectedResource is null)
            return;

        var result = _access.SetAccessRights(_actor, dialog.SelectedResource, dialog.SelectedUser, dialog.SelectedRights, dialog.SelectedTime);
        if (!result.Success)
            Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    private void EditMatrixCell()
    {
        var cell = _matrixGrid.CurrentCell;
        if (cell is null || cell.ColumnIndex == 0)
            return;
        EditRights(_matrixGrid.Rows[cell.RowIndex].Cells[0].Value as string, _matrixGrid.Columns[cell.ColumnIndex].Name);
    }

    private void GrantFromResourceTab() =>
        EditRights(_aclGrid.CurrentRow?.Cells[0].Value as string, SelectedResource?.FileName);

    private void GrantFromUserTab() =>
        EditRights(_usersGrid.CurrentRow?.Cells[0].Value as string, _capabilitiesGrid.CurrentRow?.Cells[0].Value as string);

    private void RevokeFromResourceTab()
    {
        if (SelectedResource is not { } resource || _aclGrid.CurrentRow?.Cells[0].Value is not string userName)
            return;
        Revoke(resource.FileName, userName);
    }

    private void RevokeFromUserTab()
    {
        if (_usersGrid.CurrentRow?.Cells[0].Value is not string userName ||
            _capabilitiesGrid.CurrentRow?.Cells[0].Value is not string fileName)
            return;
        Revoke(fileName, userName);
    }

    private void Revoke(string fileName, string userName)
    {
        if (!Dialogs.Confirm(this, $"Відкликати всі права «{userName}» на «{fileName}»?"))
            return;
        var result = _access.RevokeAccessRights(_actor, fileName, userName);
        if (!result.Success)
            Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    private void ChangeOwner()
    {
        if (SelectedResource is not { } resource)
            return;
        string? owner = Dialogs.ChooseUser(this, "Власник ресурсу", $"Власник ресурсу «{resource.FileName}»:",
            _access.GetUsers().Select(u => u.UserName).ToList(), resource.Owner);
        if (owner is null)
            return;
        var result = _access.SetResourceOwner(_actor, resource.FileName, owner);
        if (!result.Success)
            Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    /// <summary>Додавання нового ресурсу: власник — адміністратор, далі одразу надання прав.</summary>
    private void AddResource()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Новий ресурс — виберіть файл",
            Filter = ResourceKinds.OpenFileFilter,
            InitialDirectory = _access.DataDirectory,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var result = _access.RegisterResourceDiscretionary(_actor, dialog.FileName);
        if (!result.Success)
        {
            Dialogs.Error(this, result.Message);
            return;
        }
        Dialogs.Info(this, result.Message);
        RefreshAll();
        SelectResource(Path.GetFileName(dialog.FileName));
        EditRights(null, Path.GetFileName(dialog.FileName));
    }

    /// <summary>Пошук нових файлів у Data: вони реєструються без власника і без прав.</summary>
    private void Synchronize()
    {
        var added = _access.SynchronizeWithDataDirectory();
        Dialogs.Info(this, added.Count == 0
            ? "Нових файлів у каталозі Data не знайдено."
            : $"Знайдено нові файли: {string.Join(", ", added.Select(r => r.FileName))}.\n" +
              "Їх зареєстровано без власника і без прав — доступу до них немає ні в кого, доки ви не надасте права.");
        _tabs.SelectedIndex = 1;
        RefreshAll();
    }
}
