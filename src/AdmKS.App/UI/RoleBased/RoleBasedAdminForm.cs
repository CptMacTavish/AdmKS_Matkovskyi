// ============================================================================
// Файл: UI/RoleBased/RoleBasedAdminForm.cs
// Призначення: ВІКНО «РОЛЬОВЕ РОЗМЕЖУВАННЯ ДОСТУПУ» — налаштування ролей
// (Лаб. №4, п. 3–4). Відкриває лише адміністратор.
//
//   • угорі — «Застосувати спроєктовану схему ролей» (Schemes/RoleBasedScheme.cs);
//   • вкладка «Ролі» — список ролей (час дії, успадковані ролі, користувачі) і
//     привілеї вибраної ролі (власні та успадковані); кнопки «Створити роль»,
//     «Змінити роль», «Видалити роль», «Надати / змінити привілей», «Відкликати
//     привілей», «Додати ресурс», «Знайти нові файли»;
//   • вкладка «Привілеї ролей» — матриця «ролі × ресурси» (PA); подвійне
//     клацання — змінити привілей;
//   • вкладка «Призначення ролей» — матриця «користувачі × ролі» (UA) і ролі,
//     активні зараз (сеанс); подвійне клацання — змінити ролі користувача.
// Усі зміни виконує AccessControlService, який ще раз перевіряє повноваження.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>Керування ролями, привілеями ролей і призначенням ролей.</summary>
public sealed class RoleBasedAdminForm : Form
{
    private static readonly Color OwnColor = Color.FromArgb(232, 245, 233);
    private static readonly Color InheritedColor = Color.FromArgb(227, 242, 253);
    private static readonly Color NoneColor = Color.FromArgb(255, 235, 238);

    private readonly AccessControlService _access;
    private readonly string _actor;

    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly DataGridView _rolesGrid = CreateGrid();
    private readonly DataGridView _permissionsGrid = CreateGrid();
    private readonly DataGridView _paGrid = CreateGrid();
    private readonly DataGridView _uaGrid = CreateGrid();

    public RoleBasedAdminForm(AccessControlService access, User actor)
    {
        _access = access;
        _actor = actor.UserName;

        Text = $"Рольове розмежування доступу — {AppInfo.WindowTitle}";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(1180, 560);
        MinimumSize = new Size(880, 420);

        // --- Верхня панель ---
        var applySchemeButton = new Button { Text = "Застосувати спроєктовану схему ролей", AutoSize = true };
        applySchemeButton.Click += (_, _) => ApplyScheme();
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 4), WrapContents = false };
        top.Controls.Add(applySchemeButton);
        top.Controls.Add(new Label
        {
            Text = $"Адміністратор: {_actor} — створює ролі, надає їм привілеї, будує ієрархію ролей і призначає ролі користувачам.",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(12, 7, 3, 3),
        });

        // --- Вкладка «Ролі» ---
        _rolesGrid.Columns.Add("Role", "Роль");
        _rolesGrid.Columns.Add("Time", "Час дії (обмеження)");
        _rolesGrid.Columns.Add("Inherits", "Успадковує ролі");
        _rolesGrid.Columns.Add("Members", "Користувачі");
        _rolesGrid.Columns["Time"]!.FillWeight = 130;
        _rolesGrid.Columns["Members"]!.FillWeight = 140;
        _rolesGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _rolesGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _rolesGrid.SelectionChanged += (_, _) => RefreshPermissions();
        _rolesGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditRole(SelectedRoleName); };

        _permissionsGrid.Columns.Add("File", "Ресурс (об'єкт)");
        _permissionsGrid.Columns.Add("Rights", "Права");
        _permissionsGrid.Columns.Add("Source", "Звідки");
        _permissionsGrid.Columns["Rights"]!.FillWeight = 150;
        _permissionsGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditPermission(SelectedRoleName, _permissionsGrid.CurrentRow?.Cells[0].Value as string); };

        var createButton = new Button { Text = "Створити роль…" };
        var editButton = new Button { Text = "Змінити роль…" };
        var deleteButton = new Button { Text = "Видалити роль" };
        var permissionButton = new Button { Text = "Надати / змінити привілей…" };
        var revokeButton = new Button { Text = "Відкликати привілей" };
        var addResourceButton = new Button { Text = "Додати ресурс…" };
        var syncButton = new Button { Text = "Знайти нові файли в Data" };
        createButton.Click += (_, _) => EditRole(null);
        editButton.Click += (_, _) => EditRole(SelectedRoleName);
        deleteButton.Click += (_, _) => DeleteRole();
        permissionButton.Click += (_, _) => EditPermission(SelectedRoleName, _permissionsGrid.CurrentRow?.Cells[0].Value as string);
        revokeButton.Click += (_, _) => RevokePermission();
        addResourceButton.Click += (_, _) => AddResource();
        syncButton.Click += (_, _) => Synchronize();

        var rolesSplit = new SplitContainer { Dock = DockStyle.Fill };
        rolesSplit.Panel1.Controls.Add(_rolesGrid);
        rolesSplit.Panel2.Controls.Add(_permissionsGrid);
        var rolesPage = new TabPage("Ролі");
        rolesPage.Controls.Add(rolesSplit);
        rolesPage.Controls.Add(BottomRow(createButton, editButton, deleteButton, permissionButton, revokeButton, addResourceButton, syncButton));

        // --- Вкладка «Привілеї ролей» (PA: ролі × ресурси) ---
        _paGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _paGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _paGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _paGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _paGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        _paGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex > 0) EditPaCell(); };
        var editPaButton = new Button { Text = "Змінити привілей ролі…" };
        editPaButton.Click += (_, _) => EditPaCell();
        var paPage = new TabPage("Привілеї ролей (ролі × ресурси)");
        paPage.Controls.Add(_paGrid);
        paPage.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Padding = new Padding(6, 5, 6, 0),
            Text = "r — перегляд, w — редагування і збереження, e — виконання. Зелене — власний привілей ролі, " +
                   "блакитне — успадкований від молодшої ролі. Подвійне клацання — змінити привілей.",
        });
        paPage.Controls.Add(BottomRow(editPaButton));

        // --- Вкладка «Призначення ролей» (UA: користувачі × ролі) ---
        _uaGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _uaGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditUserRoles(SelectedUaUser); };
        var userRolesButton = new Button { Text = "Змінити ролі користувача…" };
        userRolesButton.Click += (_, _) => EditUserRoles(SelectedUaUser);
        var uaPage = new TabPage("Призначення ролей користувачам");
        uaPage.Controls.Add(_uaGrid);
        uaPage.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Padding = new Padding(6, 5, 6, 0),
            Text = "✔ — роль призначено. «Активні зараз» — ролі сеансу користувача з урахуванням часу дії. " +
                   "Подвійне клацання — змінити ролі користувача.",
        });
        uaPage.Controls.Add(BottomRow(userRolesButton));

        _tabs.TabPages.AddRange([rolesPage, paPage, uaPage]);

        var closeButton = new Button { Text = "Закрити", DialogResult = DialogResult.Cancel };
        var bottom = Dialogs.CreateButtonRow(closeButton);
        bottom.Dock = DockStyle.Bottom;
        bottom.Padding = new Padding(8);
        CancelButton = closeButton;

        Controls.Add(_tabs);
        Controls.Add(top);
        Controls.Add(bottom);

        Load += (_, _) => rolesSplit.SplitterDistance = 600;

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

    private List<Resource> Resources() =>
        _access.GetResources()
            .OrderBy(r => SchemeResources.OrderOf(r.FileName))
            .ThenBy(r => r.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private string? SelectedRoleName => _rolesGrid.CurrentRow?.Cells[0].Value as string;

    private string? SelectedUaUser => _uaGrid.CurrentRow?.Cells[0].Value as string;

    /// <summary>Власні та успадковані права ролі на ресурс.</summary>
    private (DiscretionaryRight Own, DiscretionaryRight Inherited, string Sources) RoleRights(string roleName, string fileName)
    {
        var own = _access.FindRole(roleName)?.FindPermission(fileName)?.Rights ?? DiscretionaryRight.None;
        var inherited = _access.GetEffectivePermissions(roleName)
            .Where(p => string.Equals(p.FileName, fileName, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(p.Source, roleName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return (own, inherited.Aggregate(DiscretionaryRight.None, (acc, p) => acc | p.Rights),
                string.Join(", ", inherited.Select(p => p.Source).Distinct()
                    .OrderBy(s => _access.GetRoles().ToList().FindIndex(r => r.Name == s))));
    }

    /// <summary>Короткий опис прав: «перегляд, редагування», «виконання».</summary>
    private static string ShortWords(DiscretionaryRight rights)
    {
        var parts = new List<string>();
        if (rights.HasFlag(DiscretionaryRight.Read)) parts.Add("перегляд");
        if (rights.HasFlag(DiscretionaryRight.Write)) parts.Add("редагування");
        if (rights.HasFlag(DiscretionaryRight.Execute)) parts.Add("виконання");
        return string.Join(", ", parts);
    }

    // ---------------- Оновлення таблиць ----------------

    /// <summary>Перечитує всі таблиці.</summary>
    public void RefreshAll()
    {
        string? selectedRole = SelectedRoleName;
        _rolesGrid.Rows.Clear();
        foreach (var role in _access.GetRoles())
        {
            var members = _access.GetRoleMembers(role.Name);
            int i = _rolesGrid.Rows.Add(role.Name, role.TimeText,
                role.Inherits.Count == 0 ? "—" : string.Join(", ", role.Inherits),
                members.Count == 0 ? "— не призначено —" : string.Join(", ", members));
            _rolesGrid.Rows[i].Cells[0].Style.Font = new Font(_rolesGrid.Font, FontStyle.Bold);
            _rolesGrid.Rows[i].Cells[0].ToolTipText = role.Description;
            if (members.Count == 0 || role.Permissions.Count + role.Inherits.Count == 0)
                _rolesGrid.Rows[i].DefaultCellStyle.BackColor = Dialogs.UnlabeledRowColor;
            if (role.Name == selectedRole)
                _rolesGrid.CurrentCell = _rolesGrid.Rows[i].Cells[0];
        }
        RefreshPermissions();
        RefreshPa();
        RefreshUa();
    }

    private void RefreshPermissions()
    {
        _permissionsGrid.Rows.Clear();
        if (SelectedRoleName is not { } roleName)
            return;
        foreach (var resource in Resources())
        {
            var (own, inherited, sources) = RoleRights(roleName, resource.FileName);
            if (own != DiscretionaryRight.None)
            {
                int i = _permissionsGrid.Rows.Add(resource.FileName, $"{own.ToShortCode()} ({ShortWords(own)})", "власний привілей");
                _permissionsGrid.Rows[i].DefaultCellStyle.BackColor = OwnColor;
            }
            if (inherited != DiscretionaryRight.None)
            {
                int i = _permissionsGrid.Rows.Add(resource.FileName, $"{inherited.ToShortCode()} ({ShortWords(inherited)})",
                    $"успадковано від: {sources}");
                _permissionsGrid.Rows[i].DefaultCellStyle.BackColor = InheritedColor;
            }
        }
    }

    private void RefreshPa()
    {
        var resources = Resources();
        _paGrid.Rows.Clear();
        _paGrid.Columns.Clear();
        _paGrid.Columns.Add("Role", "Роль \\ ресурс");
        _paGrid.Columns[0].FillWeight = 110;
        foreach (var resource in resources)
        {
            int c = _paGrid.Columns.Add(resource.FileName, $"{resource.FileName}\n{resource.Kind.ToDisplayName().ToLowerInvariant()}");
            _paGrid.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _paGrid.Columns[c].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }

        foreach (var role in _access.GetRoles())
        {
            var row = _paGrid.Rows[_paGrid.Rows.Add()];
            row.Cells[0].Value = $"{role.Name}\n{role.TimeText}";
            row.Cells[0].Style.Font = new Font(_paGrid.Font, FontStyle.Bold);
            for (int r = 0; r < resources.Count; r++)
            {
                var (own, inherited, sources) = RoleRights(role.Name, resources[r].FileName);
                var cell = row.Cells[r + 1];
                var extra = inherited & ~own;
                cell.Value = own == DiscretionaryRight.None && extra == DiscretionaryRight.None ? "–"
                    : (own != DiscretionaryRight.None ? own.ToShortCode() : "") +
                      (extra != DiscretionaryRight.None ? $"{(own != DiscretionaryRight.None ? "\n" : "")}+ {extra.ToShortCode()} (від: {sources})" : "");
                cell.Style.BackColor = own != DiscretionaryRight.None ? OwnColor : extra != DiscretionaryRight.None ? InheritedColor : NoneColor;
            }
        }
        _paGrid.ClearSelection();
    }

    private void RefreshUa()
    {
        var roles = _access.GetRoles();
        string? selected = SelectedUaUser;
        _uaGrid.Rows.Clear();
        _uaGrid.Columns.Clear();
        _uaGrid.Columns.Add("User", "Користувач");
        foreach (var role in roles)
        {
            int c = _uaGrid.Columns.Add("r_" + role.Name, role.Name);
            _uaGrid.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _uaGrid.Columns[c].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
        int activeColumn = _uaGrid.Columns.Add("Active", $"Активні зараз ({TimeRestriction.MomentText(_access.Clock())})");
        _uaGrid.Columns[activeColumn].FillWeight = 180;

        foreach (var user in _access.GetUsers())
        {
            var userRoles = _access.GetUserRoles(user.UserName);
            var row = _uaGrid.Rows[_uaGrid.Rows.Add()];
            row.Cells[0].Value = user.UserName;
            row.Cells[0].Style.Font = new Font(_uaGrid.Font, FontStyle.Bold);
            for (int r = 0; r < roles.Count; r++)
            {
                bool has = userRoles.Contains(roles[r]);
                row.Cells[r + 1].Value = has ? "✔" : "";
                row.Cells[r + 1].Style.BackColor = has ? OwnColor : SystemColors.Window;
            }
            var active = _access.GetActiveRoles(user.UserName);
            row.Cells[activeColumn].Value = userRoles.Count == 0 ? "— ролей не призначено —"
                : active.Count == 0 ? "немає (поза часом дії ролей)" : string.Join(", ", active.Select(a => a.Name));
            if (userRoles.Count == 0)
                row.DefaultCellStyle.BackColor = Dialogs.UnlabeledRowColor;
            if (user.UserName == selected)
                _uaGrid.CurrentCell = row.Cells[0];
        }
    }

    /// <summary>Вибір ролі на вкладці «Ролі» (для демонстрації).</summary>
    public void SelectRole(string roleName)
    {
        _tabs.SelectedIndex = 0;
        foreach (DataGridViewRow row in _rolesGrid.Rows)
            if (row.Cells[0].Value as string == roleName) { _rolesGrid.CurrentCell = row.Cells[0]; break; }
        RefreshPermissions();
    }

    /// <summary>Вибір користувача на вкладці «Призначення ролей».</summary>
    public void SelectUser(string userName)
    {
        _tabs.SelectedIndex = 2;
        foreach (DataGridViewRow row in _uaGrid.Rows)
            if (row.Cells[0].Value as string == userName) { _uaGrid.CurrentCell = row.Cells[0]; break; }
    }

    // ---------------- Дії ----------------

    private void ApplyScheme()
    {
        if (!Dialogs.Confirm(this, "Створити ролі «Оператор», «Дизайнер», «Керівник», надати їм привілеї та призначити\n" +
                                   "ролі користувачам відповідно до спроєктованої схеми?\n" +
                                   "Привілеї цих ролей і ролі користувачів Matkovskyi_1 … _5 буде перезаписано."))
            return;

        var result = _access.ApplyRoleBasedScheme(_actor);
        if (result.Success) Dialogs.Info(this, result.Message);
        else Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    /// <summary>Створення (roleName = null) або зміна ролі.</summary>
    public void EditRole(string? roleName)
    {
        var current = roleName is null ? null : _access.FindRole(roleName);
        using var dialog = new RoleEditDialog(_access.GetRoles().Where(r => r != current).ToList(), current);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var result = current is null
            ? _access.CreateRole(_actor, dialog.RoleName, dialog.RoleDescription, dialog.SelectedInherits, dialog.SelectedTime)
            : _access.UpdateRole(_actor, current.Name, dialog.RoleName, dialog.RoleDescription, dialog.SelectedInherits, dialog.SelectedTime);
        if (!result.Success)
        {
            Dialogs.Error(this, result.Message);
            return;
        }
        RefreshAll();
        SelectRole(dialog.RoleName);

        // Нова роль ще не має привілеїв — одразу пропонуємо їх надати.
        if (current is null && Dialogs.Confirm(this, result.Message + "\n\nНадати ролі привілей на ресурс зараз?"))
            EditPermission(dialog.RoleName, null);
    }

    private void DeleteRole()
    {
        if (SelectedRoleName is not { } roleName)
            return;
        var members = _access.GetRoleMembers(roleName);
        if (!Dialogs.Confirm(this, $"Видалити роль «{roleName}»?" +
                                   (members.Count > 0 ? $"\nЇї буде знято з користувачів: {string.Join(", ", members)}." : "")))
            return;
        var result = _access.DeleteRole(_actor, roleName);
        if (!result.Success) Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    /// <summary>Діалог привілею ролі на ресурс.</summary>
    public void EditPermission(string? roleName, string? fileName)
    {
        var roles = _access.GetRoles();
        if (roles.Count == 0)
        {
            Dialogs.Info(this, "Спочатку створіть роль.");
            return;
        }

        using var dialog = new RolePermissionDialog(roles.Select(r => r.Name).ToList(), Resources(), roleName, fileName,
            (role, file) => RoleRights(role, file).Own,
            (role, file) => RoleRights(role, file) is { Inherited: not DiscretionaryRight.None } x
                ? $"Успадковано від ролей {x.Sources}: {x.Inherited.ToShortCode()} (змінюється в тих ролях)."
                : "");
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedRole is null || dialog.SelectedResource is null)
            return;

        // Зняті всі права, а власного привілею й не було — нічого не змінюємо.
        if (dialog.SelectedRights == DiscretionaryRight.None &&
            RoleRights(dialog.SelectedRole, dialog.SelectedResource).Own == DiscretionaryRight.None)
            return;

        var result = _access.SetRolePermission(_actor, dialog.SelectedRole, dialog.SelectedResource, dialog.SelectedRights);
        if (!result.Success) Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    private void RevokePermission()
    {
        if (SelectedRoleName is not { } roleName || _permissionsGrid.CurrentRow?.Cells[0].Value is not string fileName)
            return;
        if (RoleRights(roleName, fileName).Own == DiscretionaryRight.None)
        {
            Dialogs.Info(this, "Це успадкований привілей: його можна змінити лише в ролі, від якої він успадкований.");
            return;
        }
        if (!Dialogs.Confirm(this, $"Відкликати привілей ролі «{roleName}» на «{fileName}»?"))
            return;
        var result = _access.SetRolePermission(_actor, roleName, fileName, DiscretionaryRight.None);
        if (!result.Success) Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    private void EditPaCell()
    {
        var cell = _paGrid.CurrentCell;
        if (cell is null || cell.ColumnIndex == 0)
            return;
        string? roleName = (_paGrid.Rows[cell.RowIndex].Cells[0].Value as string)?.Split('\n')[0];
        EditPermission(roleName, _paGrid.Columns[cell.ColumnIndex].Name);
    }

    /// <summary>Зміна ролей користувача (також одразу після додавання нового користувача).</summary>
    public void EditUserRoles(string? userName)
    {
        if (userName is null)
            return;
        if (ShowUserRolesDialog(this, _access, _actor, userName))
            RefreshAll();
        SelectUser(userName);
    }

    /// <summary>
    /// Діалог ролей користувача і застосування змін (призначення / зняття ролей).
    /// Повертає true, якщо щось змінилося.
    /// </summary>
    public static bool ShowUserRolesDialog(IWin32Window owner, AccessControlService access, string actor, string userName)
    {
        var roles = access.GetRoles();
        if (roles.Count == 0)
        {
            Dialogs.Info(owner, "Ролей ще немає: спочатку створіть ролі або застосуйте спроєктовану схему.");
            return false;
        }

        var before = access.GetUserRoles(userName).Select(r => r.Name).ToList();
        using var dialog = new UserRolesDialog(userName, roles, before);
        if (dialog.ShowDialog(owner) != DialogResult.OK)
            return false;

        var after = dialog.SelectedRoles;
        var errors = new List<string>();
        foreach (string role in before.Except(after, StringComparer.OrdinalIgnoreCase))
            if (access.RevokeRole(actor, userName, role) is { Success: false } r) errors.Add(r.Message);
        foreach (string role in after.Except(before, StringComparer.OrdinalIgnoreCase))
            if (access.AssignRole(actor, userName, role) is { Success: false } r) errors.Add(r.Message);
        if (errors.Count > 0)
            Dialogs.Error(owner, string.Join("\n", errors));
        return true;
    }

    /// <summary>Додавання нового ресурсу: далі одразу надання привілею ролі.</summary>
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

        var result = _access.RegisterResourceRoleBased(_actor, dialog.FileName);
        if (!result.Success)
        {
            Dialogs.Error(this, result.Message);
            return;
        }
        Dialogs.Info(this, result.Message);
        RefreshAll();
        EditPermission(SelectedRoleName, Path.GetFileName(dialog.FileName));
    }

    /// <summary>Пошук нових файлів у Data: вони реєструються, але привілеїв на них немає в жодної ролі.</summary>
    private void Synchronize()
    {
        var added = _access.SynchronizeWithDataDirectory();
        Dialogs.Info(this, added.Count == 0
            ? "Нових файлів у каталозі Data не знайдено."
            : $"Знайдено нові файли: {string.Join(", ", added.Select(r => r.FileName))}.\n" +
              "Привілеїв на них ще не має жодна роль — доступу немає ні в кого, доки ви не надасте привілеї ролям.");
        RefreshAll();
    }
}
