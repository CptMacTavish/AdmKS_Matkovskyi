// ============================================================================
// Файл: UI/Mandatory/MandatoryAdminForm.cs
// Призначення: ВІКНО «МАНДАТНЕ РОЗМЕЖУВАННЯ ДОСТУПУ» — налаштування міток
// (Лаб. №2, п. 2–3). Доступне лише адміністраторам.
//
//   • угорі — вибір моделі (ієрархічна / неієрархічна) і кнопка
//     «Застосувати спроєктовану схему» (MandatoryScheme.cs);
//   • вкладка «Рівні доступу користувачів» — таблиця користувачів і кнопка
//     «Змінити рівень доступу…»;
//   • вкладка «Мітки конфіденційності ресурсів» — таблиця файлів Data,
//     кнопки «Змінити мітку…», «Додати ресурс…» (новий файл з обов'язковою
//     міткою) і «Знайти нові файли в Data»;
//   • об'єкти без мітки виділені жовтим кольором.
// Усі зміни виконує AccessControlService, який ще раз перевіряє права адміністратора.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>Керування рівнями доступу користувачів і мітками ресурсів.</summary>
public sealed class MandatoryAdminForm : Form
{
    private readonly AccessControlService _access;
    private readonly string _actor;

    private readonly ComboBox _modelCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330 };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly DataGridView _usersGrid = CreateGrid();
    private readonly DataGridView _resourcesGrid = CreateGrid();
    private bool _loading;

    public MandatoryAdminForm(AccessControlService access, User actor)
    {
        _access = access;
        _actor = actor.UserName;

        Text = $"Мандатне розмежування доступу — {AppInfo.WindowTitle}";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(980, 480);
        MinimumSize = new Size(800, 380);

        // --- Верхня панель: модель і застосування схеми ---
        foreach (var model in Enum.GetValues<AccessModelKind>())
            _modelCombo.Items.Add(new ModelItem(model));
        _modelCombo.SelectedIndexChanged += (_, _) => ChangeModel();

        var applySchemeButton = new Button { Text = "Застосувати спроєктовану схему", AutoSize = true };
        applySchemeButton.Click += (_, _) => ApplyScheme();

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 4), WrapContents = false };
        top.Controls.Add(new Label { Text = "Модель:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        top.Controls.Add(_modelCombo);
        top.Controls.Add(applySchemeButton);
        top.Controls.Add(new Label
        {
            Text = $"Адміністратор: {_actor}",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(12, 7, 3, 3),
        });

        // --- Вкладка «Користувачі» ---
        _usersGrid.Columns.Add("UserName", "Користувач (суб'єкт)");
        _usersGrid.Columns.Add("Role", "Роль");
        _usersGrid.Columns.Add("Level", "Рівень доступу");
        _usersGrid.Columns.Add("Rank", "Номер рівня");
        _usersGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) ChangeClearance(); };

        var changeClearanceButton = new Button { Text = "Змінити рівень доступу…" };
        changeClearanceButton.Click += (_, _) => ChangeClearance();
        var usersPage = new TabPage("Рівні доступу користувачів");
        usersPage.Controls.Add(_usersGrid);
        usersPage.Controls.Add(BottomRow(changeClearanceButton));

        // --- Вкладка «Ресурси» ---
        _resourcesGrid.Columns.Add("File", "Ресурс (об'єкт)");
        _resourcesGrid.Columns.Add("Kind", "Тип");
        _resourcesGrid.Columns.Add("Label", "Мітка конфіденційності");
        _resourcesGrid.Columns.Add("AssignedBy", "Призначив");
        _resourcesGrid.Columns.Add("AssignedAt", "Коли");
        _resourcesGrid.Columns.Add("State", "Файл");
        _resourcesGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) ChangeLabel(); };

        var changeLabelButton = new Button { Text = "Змінити мітку…" };
        var addResourceButton = new Button { Text = "Додати ресурс…" };
        var syncButton = new Button { Text = "Знайти нові файли в Data" };
        changeLabelButton.Click += (_, _) => ChangeLabel();
        addResourceButton.Click += (_, _) => AddResource();
        syncButton.Click += (_, _) => Synchronize();
        var resourcesPage = new TabPage("Мітки конфіденційності ресурсів");
        resourcesPage.Controls.Add(_resourcesGrid);
        resourcesPage.Controls.Add(BottomRow(changeLabelButton, addResourceButton, syncButton));

        _tabs.TabPages.Add(usersPage);
        _tabs.TabPages.Add(resourcesPage);

        var closeButton = new Button { Text = "Закрити", DialogResult = DialogResult.Cancel };
        var bottom = Dialogs.CreateButtonRow(closeButton);
        bottom.Dock = DockStyle.Bottom;
        bottom.Padding = new Padding(8);
        CancelButton = closeButton;

        Controls.Add(_tabs);
        Controls.Add(top);
        Controls.Add(bottom);

        _access.SynchronizeWithDataDirectory();
        RefreshAll();
    }

    /// <summary>Вкладки (для демонстрації можна перемкнути на «Ресурси»).</summary>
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
        // CreateButtonRow додає кнопки у зворотному порядку для RightToLeft — повертаємо порядок.
        var controls = row.Controls.Cast<Control>().Reverse().ToList();
        row.Controls.Clear();
        row.Controls.AddRange(controls.ToArray());
        return row;
    }

    /// <summary>Перечитує модель, користувачів і ресурси.</summary>
    public void RefreshAll()
    {
        _loading = true;
        _modelCombo.SelectedIndex = (int)_access.AccessModel;
        _loading = false;

        string? selectedUser = _usersGrid.CurrentRow?.Cells[0].Value as string;
        _usersGrid.Rows.Clear();
        foreach (var user in _access.GetUsers())
        {
            int i = _usersGrid.Rows.Add(user.UserName, user.RoleName, user.Clearance.ToDisplayName(),
                user.Clearance is { } level ? level.Rank().ToString() : "—");
            var row = _usersGrid.Rows[i];
            row.Cells["Level"].Style.ForeColor = Dialogs.LevelColor(user.Clearance);
            row.Cells["Level"].Style.Font = new Font(_usersGrid.Font, FontStyle.Bold);
            if (user.Clearance is null)
                row.DefaultCellStyle.BackColor = Dialogs.UnlabeledRowColor;
            if (user.UserName == selectedUser)
                _usersGrid.CurrentCell = row.Cells[0];
        }

        string? selectedResource = _resourcesGrid.CurrentRow?.Cells[0].Value as string;
        _resourcesGrid.Rows.Clear();
        foreach (var resource in _access.GetResources().OrderBy(r => r.FileName, StringComparer.OrdinalIgnoreCase))
        {
            int i = _resourcesGrid.Rows.Add(resource.FileName, resource.Kind.ToDisplayName(), resource.Label.ToDisplayName(),
                resource.LabelAssignedBy ?? "—", resource.LabelAssignedAt?.ToString("g") ?? "—",
                _access.ResourceFileExists(resource) ? "є" : "відсутній");
            var row = _resourcesGrid.Rows[i];
            row.Cells["Label"].Style.ForeColor = Dialogs.LevelColor(resource.Label);
            row.Cells["Label"].Style.Font = new Font(_resourcesGrid.Font, FontStyle.Bold);
            if (resource.Label is null)
                row.DefaultCellStyle.BackColor = Dialogs.UnlabeledRowColor;
            if (resource.FileName == selectedResource)
                _resourcesGrid.CurrentCell = row.Cells[0];
        }
    }

    private void ChangeModel()
    {
        if (_loading || _modelCombo.SelectedItem is not ModelItem item || item.Model == _access.AccessModel)
            return;

        var result = _access.SetAccessModel(_actor, item.Model);
        if (!result.Success)
            Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    private void ApplyScheme()
    {
        if (!Dialogs.Confirm(this, "Призначити рівні доступу та мітки відповідно до спроєктованої схеми?\n" +
                                   "Поточні рівні та мітки користувачів і ресурсів зі схеми буде перезаписано."))
            return;

        var result = _access.ApplyDesignedScheme(_actor);
        if (result.Success) Dialogs.Info(this, result.Message);
        else Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    /// <summary>Призначення рівня доступу вибраному користувачу.</summary>
    private void ChangeClearance()
    {
        if (_usersGrid.CurrentRow?.Cells[0].Value is not string userName)
            return;

        var user = _access.GetUsers().First(u => u.UserName == userName);
        var level = Dialogs.ChooseLevel(this, "Рівень доступу користувача",
            $"Рівень доступу для користувача «{userName}»:", user.Clearance);
        if (level is null)
            return;

        var result = _access.SetUserClearance(_actor, userName, level.Value);
        if (!result.Success)
            Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    /// <summary>Призначення мітки конфіденційності вибраному ресурсу.</summary>
    private void ChangeLabel()
    {
        if (_resourcesGrid.CurrentRow?.Cells[0].Value is not string fileName || _access.FindResource(fileName) is not { } resource)
            return;

        var label = Dialogs.ChooseLevel(this, "Мітка конфіденційності ресурсу",
            $"Мітка конфіденційності для ресурсу «{fileName}» ({resource.Kind.ToDisplayName().ToLowerInvariant()}):",
            resource.Label);
        if (label is null)
            return;

        var result = _access.SetResourceLabel(_actor, fileName, label.Value);
        if (!result.Success)
            Dialogs.Error(this, result.Message);
        RefreshAll();
    }

    /// <summary>Додавання нового ресурсу: вибір файлу і ОБОВ'ЯЗКОВЕ призначення мітки.</summary>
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

        var label = Dialogs.ChooseLevel(this, "Мітка конфіденційності нового ресурсу",
            $"Мітка конфіденційності для «{Path.GetFileName(dialog.FileName)}»:", null);
        if (label is null)
            return;

        var result = _access.RegisterResource(_actor, dialog.FileName, label.Value);
        if (result.Success) Dialogs.Info(this, result.Message);
        else Dialogs.Error(this, result.Message);
        _tabs.SelectedIndex = 1;
        RefreshAll();
    }

    /// <summary>Пошук нових файлів у Data: вони реєструються без мітки (доступ заборонено).</summary>
    private void Synchronize()
    {
        var added = _access.SynchronizeWithDataDirectory();
        Dialogs.Info(this, added.Count == 0
            ? "Нових файлів у каталозі Data не знайдено."
            : $"Знайдено нові файли: {string.Join(", ", added.Select(r => r.FileName))}.\n" +
              "Їх зареєстровано БЕЗ мітки — доступ до них заборонено, доки ви не призначите мітку.");
        _tabs.SelectedIndex = 1;
        RefreshAll();
    }

    private sealed record ModelItem(AccessModelKind Model)
    {
        public override string ToString() => Model.ToDisplayName();
    }
}
