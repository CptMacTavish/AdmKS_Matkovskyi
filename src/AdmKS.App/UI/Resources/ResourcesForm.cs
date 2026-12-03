// ============================================================================
// Файл: UI/Resources/ResourcesForm.cs
// Призначення: ВІКНО «РЕСУРСИ КАТАЛОГУ DATA» для користувача, який увійшов (Лаб. №2).
//
//   • угорі — ім'я користувача, його рівень доступу і поточна модель;
//   • таблиця всіх ресурсів: файл, тип, мітка конфіденційності, що входить
//     у повний доступ, і ЯКІ ПРАВА має цей користувач (з причиною):
//     «читання та редагування» / «виконання» — зелені, «читання» — жовті,
//     «заборонено» — червоні;
//   • [Лаб. №3] при дискреційній технології замість мітки показано власника,
//     а права — з матриці доступу (r / w / e) з обмеженнями за часом;
//   • «Відкрити» — перегляд, редагування і збереження текстового або
//     графічного файлу (при праві «читання» — лише перегляд); «Виконати» — запуск .exe.
// Кнопки доступні і для заборонених ресурсів: так видно, що навіть при
// прямій спробі монітор звернень відхиляє операцію і пише її в журнал.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>Перелік ресурсів з правами поточного користувача та дії над ними.</summary>
public sealed class ResourcesForm : Form
{
    private readonly AccessControlService _access;
    private readonly string _userName;

    private readonly Label _headerLabel = new()
    {
        Dock = DockStyle.Top,
        AutoSize = false,
        Height = 52,
        Padding = new Padding(10, 6, 10, 0),
        Font = new Font("Segoe UI", 10F),
    };

    private readonly DataGridView _grid = new()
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

    private readonly Button _openButton = new() { Text = "Відкрити (перегляд / редагування)…" };
    private readonly Button _executeButton = new() { Text = "Виконати" };
    private readonly Button _refreshButton = new() { Text = "Оновити" };
    private readonly Button _closeButton = new() { Text = "Закрити", DialogResult = DialogResult.Cancel };

    public ResourcesForm(AccessControlService access, User currentUser)
    {
        _access = access;
        _userName = currentUser.UserName;

        Text = $"Ресурси каталогу Data — {AppInfo.WindowTitle}";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(1180, 420);
        MinimumSize = new Size(760, 300);
        CancelButton = _closeButton;

        _grid.Columns.Add("File", "Файл");
        _grid.Columns.Add("Kind", "Тип");
        _grid.Columns.Add("Label", "Мітка конфіденційності");
        _grid.Columns.Add("Full", "Повний доступ — це");
        _grid.Columns.Add("Access", "Ваш доступ");
        _grid.Columns.Add("Reason", "Причина (рішення монітора звернень)");
        _grid.Columns["File"]!.FillWeight = 70;
        _grid.Columns["Kind"]!.FillWeight = 70;
        _grid.Columns["Label"]!.FillWeight = 75;
        _grid.Columns["Full"]!.FillWeight = 85;
        _grid.Columns["Full"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _grid.Columns["Access"]!.FillWeight = 95;
        _grid.Columns["Access"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;   // [Лаб. №3] права + час
        _grid.Columns["Reason"]!.FillWeight = 190;
        _grid.Columns["Reason"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;   // довгі причини переносяться на новий рядок
        _grid.SelectionChanged += (_, _) => UpdateButtons();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) OpenSelected(); };

        var buttons = Dialogs.CreateButtonRow(_openButton, _executeButton, _refreshButton, _closeButton);
        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8);

        Controls.Add(_grid);
        Controls.Add(_headerLabel);
        Controls.Add(buttons);

        _openButton.Click += (_, _) => OpenSelected();
        _executeButton.Click += (_, _) => ExecuteSelected();
        _refreshButton.Click += (_, _) => RefreshGrid();

        RefreshGrid();
    }

    private Resource? SelectedResource =>
        _grid.CurrentRow?.Cells[0].Value is string name ? _access.FindResource(name) : null;

    /// <summary>Перечитує мітки і права: якщо адміністратор щойно змінив мітку — це видно одразу.</summary>
    public void RefreshGrid()
    {
        string? selected = SelectedResource?.FileName;
        _access.SynchronizeWithDataDirectory();

        var user = _access.GetUsers().FirstOrDefault(u => string.Equals(u.UserName, _userName, StringComparison.OrdinalIgnoreCase));
        var technology = _access.Technology;
        bool discretionary = technology == AccessControlTechnology.Discretionary;
        bool roleBased = technology == AccessControlTechnology.RoleBased;

        // [Лаб. №3–4] Заголовок і стовпець «Мітка / Власник / Ролі» залежать від вибраної технології.
        _headerLabel.Text = technology switch
        {
            AccessControlTechnology.Discretionary =>
                $"Користувач: {_userName}     Технологія: дискреційне розмежування доступу     " +
                $"Зараз: {TimeRestriction.MomentText(_access.Clock())}\n" +
                "Права беруться з матриці доступу: r — перегляд, w — редагування і збереження, e — виконання (з обмеженнями за часом).",
            AccessControlTechnology.RoleBased =>
                $"Користувач: {_userName}     Технологія: рольове розмежування доступу     " +
                $"Зараз: {TimeRestriction.MomentText(_access.Clock())}\n" +
                $"Ваші ролі: {RolesWithState()}. Права — об'єднання привілеїв ролей, активних зараз.",
            _ =>
                $"Користувач: {_userName}     Рівень доступу: {user?.Clearance.ToDisplayName()}\n" +
                $"Модель: {_access.AccessModel.ToDisplayName()} — {_access.AccessModel.RuleText()}",
        };
        _grid.Columns["Label"]!.HeaderText = technology switch
        {
            AccessControlTechnology.Discretionary => "Власник",
            AccessControlTechnology.RoleBased => "Ваші ролі з привілеями",
            _ => "Мітка конфіденційності",
        };

        _grid.Rows.Clear();
        foreach (var resource in _access.GetResources().OrderBy(r => r.FileName, StringComparer.OrdinalIgnoreCase))
        {
            var decision = _access.CheckRights(_userName, resource.FileName);
            bool exists = _access.ResourceFileExists(resource);

            int index = _grid.Rows.Add(
                resource.FileName,
                resource.Kind.ToDisplayName(),
                discretionary ? resource.Owner ?? "— не призначено —"
                    : roleBased ? RolesFor(resource)
                    : resource.Label.ToDisplayName(),
                resource.Kind.FullAccessDescription(),
                Dialogs.RightsText(decision),
                exists ? decision.Reason : "Файл відсутній у каталозі Data.");

            var row = _grid.Rows[index];
            row.DefaultCellStyle.BackColor = Dialogs.RightsBackColor(decision.Rights);
            row.Cells["Access"].Style.ForeColor = Dialogs.RightsForeColor(decision.Rights);
            row.Cells["Label"].Style.ForeColor = discretionary || roleBased ? SystemColors.ControlText : Dialogs.LevelColor(resource.Label);
            row.Cells["Label"].Style.Font = new Font(_grid.Font, FontStyle.Bold);

            if (string.Equals(resource.FileName, selected, StringComparison.OrdinalIgnoreCase))
                _grid.CurrentCell = row.Cells[0];
        }
        UpdateButtons();
    }

    /// <summary>[Лаб. №4] Ролі користувача з позначкою активності: «Оператор (активна), Дизайнер (неактивна)».</summary>
    private string RolesWithState()
    {
        var roles = _access.GetUserRoles(_userName);
        if (roles.Count == 0)
            return "не призначено";
        var now = _access.Clock();
        return string.Join(", ", roles.Select(r => $"{r.Name} ({(r.IsActiveAt(now) ? "активна" : "неактивна")}, {r.TimeText})"));
    }

    /// <summary>[Лаб. №4] Ролі користувача, які мають привілеї на ресурс (з урахуванням успадкування).</summary>
    private string RolesFor(Resource resource)
    {
        var names = _access.GetUserRoles(_userName)
            .Where(r => _access.GetEffectivePermissions(r.Name)
                .Any(p => string.Equals(p.FileName, resource.FileName, StringComparison.OrdinalIgnoreCase)))
            .Select(r => r.Name)
            .ToList();
        return names.Count == 0 ? "—" : string.Join(", ", names);
    }

    /// <summary>Вибір рядка за ім'ям файлу (використовується і для демонстрації).</summary>
    public void SelectResource(string fileName)
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (string.Equals(row.Cells[0].Value as string, fileName, StringComparison.OrdinalIgnoreCase))
            {
                _grid.CurrentCell = row.Cells[0];
                return;
            }
        }
    }

    /// <summary>«Відкрити» — для текстів і зображень, «Виконати» — для .exe.</summary>
    private void UpdateButtons()
    {
        var resource = SelectedResource;
        _openButton.Enabled = resource is { Kind: ResourceKind.Text or ResourceKind.Image };
        _executeButton.Enabled = resource is { Kind: ResourceKind.Executable };
    }

    /// <summary>Відкриває вибраний ресурс: текст — у редакторі, зображення — у графічному редакторі, .exe — запускає.</summary>
    public void OpenSelected()
    {
        if (SelectedResource is not { } resource)
            return;

        if (resource.Kind == ResourceKind.Executable)
        {
            ExecuteSelected();
            return;
        }

        try
        {
            // Перегляд вмісту — перше звернення до файлу, яке перевіряє монітор.
            Form editor = resource.Kind == ResourceKind.Text
                ? new TextEditorForm(_access, _userName, resource)
                : new ImageEditorForm(_access, _userName, resource);
            using (editor)
                editor.ShowDialog(this);
        }
        catch (AccessDeniedException ex)
        {
            ShowDenied(resource, ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Dialogs.Error(this, $"Не вдалося відкрити файл «{resource.FileName}»:\n{ex.Message}");
        }
        RefreshGrid();
    }

    /// <summary>Запускає вибраний виконуваний файл через монітор звернень.</summary>
    public void ExecuteSelected()
    {
        if (SelectedResource is not { Kind: ResourceKind.Executable } resource)
            return;

        try
        {
            _access.Execute(_userName, resource.FileName);
        }
        catch (AccessDeniedException ex)
        {
            ShowDenied(resource, ex);
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception)
        {
            Dialogs.Error(this, $"Не вдалося запустити «{resource.FileName}»:\n{ex.Message}");
        }
    }

    private void ShowDenied(Resource resource, AccessDeniedException ex) =>
        MessageBox.Show(this,
            $"Доступ до ресурсу «{resource.FileName}» ЗАБОРОНЕНО.\n\n" +
            $"Користувач: {_userName}\n" +
            (_access.Technology switch
            {
                AccessControlTechnology.Discretionary => $"Власник ресурсу: {resource.Owner ?? "— не призначено —"}",   // [Лаб. №3]
                AccessControlTechnology.RoleBased => $"Ваші ролі: {RolesWithState()}",                                    // [Лаб. №4]
                _ => $"Мітка ресурсу: {resource.Label.ToDisplayName()}",
            }) +
            $"\n\nПричина: {ex.Message}",
            "Доступ заборонено", MessageBoxButtons.OK, MessageBoxIcon.Stop);
}
