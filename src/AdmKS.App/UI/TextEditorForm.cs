// ============================================================================
// Файл: UI/TextEditorForm.cs
// Призначення: ПЕРЕГЛЯД, РЕДАГУВАННЯ ТА ЗБЕРЕЖЕННЯ ТЕКСТОВОГО ДОКУМЕНТА (Лаб. №2).
//
//   • вміст читається через монітор звернень (AccessControlService.ReadText):
//     якщо доступу немає — вікно не відкривається (AccessDeniedException);
//   • угорі — кольорова смуга з міткою конфіденційності («гриф»);
//   • «Зберегти» (Ctrl+S) — запис через монітор (WriteText): право на запис
//     перевіряється ЩЕ РАЗ у момент збереження, тож якщо адміністратор
//     тим часом підвищив мітку файлу, зберегти вже не вийде;
//   • режим «ЛИШЕ ЧИТАННЯ»: якщо рівень користувача на один нижчий за мітку,
//     текст відкривається тільки для перегляду, кнопка «Зберегти» вимкнена;
//   • «Зберегти як» навмисно відсутнє: інформацію не можна перенести в інший
//     файл (наприклад, з нижчою міткою) — мітка документа завжди зберігається.
// ============================================================================

using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>Редактор текстового ресурсу з перевіркою прав при кожному зверненні.</summary>
public sealed class TextEditorForm : Form
{
    private readonly AccessControlService _access;
    private readonly string _userName;
    private readonly Resource _resource;

    private readonly TextBox _textBox = new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        AcceptsReturn = true,
        AcceptsTab = true,
        Font = new Font("Consolas", 11F),
    };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private bool _modified;

    /// <exception cref="AccessDeniedException">Користувач не має права на перегляд.</exception>
    public TextEditorForm(AccessControlService access, string userName, Resource resource)
    {
        _access = access;
        _userName = userName;
        _resource = resource;

        // Перехоплення звернення «перегляд»: при забороні конструктор кидає виняток і вікно не з'являється.
        _textBox.Text = access.ReadText(userName, resource.FileName);
        _textBox.Select(0, 0);
        _textBox.TextChanged += (_, _) => SetModified(true);

        // Право «редагування і збереження» є лише при повному доступі; інакше — режим перегляду.
        ReadOnlyMode = !access.CheckAccess(userName, resource.FileName, AccessOperation.Write).Allowed;
        _textBox.ReadOnly = ReadOnlyMode;
        _textBox.BackColor = SystemColors.Window;

        Text = $"{resource.FileName} [{resource.Label.ToDisplayName()}] — " +
               (ReadOnlyMode ? "Перегляд (лише читання)" : "Текстовий редактор");
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(760, 420);
        KeyPreview = true;

        var saveButton = new Button { Text = "Зберегти (Ctrl+S)", Enabled = !ReadOnlyMode };
        var closeButton = new Button { Text = "Закрити", DialogResult = DialogResult.Cancel };
        saveButton.Click += (_, _) => Save();
        var buttons = Dialogs.CreateButtonRow(saveButton, closeButton);
        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8);

        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(_status);

        Controls.Add(_textBox);
        Controls.Add(Dialogs.CreateLabelBanner(resource.FileName, resource.Label, userName, ReadOnlyMode));
        Controls.Add(buttons);
        Controls.Add(statusStrip);
        CancelButton = closeButton;

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S && !ReadOnlyMode)
            {
                Save();
                e.SuppressKeyPress = true;
            }
        };
        FormClosing += OnFormClosing;
        SetModified(false);
    }

    /// <summary>true — користувач має лише право читання (рівень на один нижчий за мітку).</summary>
    public bool ReadOnlyMode { get; }

    /// <summary>Текстове поле — для демонстрації редагування.</summary>
    public TextBox Editor => _textBox;

    /// <summary>Зберігає документ через монітор звернень. true — збережено.</summary>
    public bool Save()
    {
        try
        {
            _access.WriteText(_userName, _resource.FileName, _textBox.Text);
            SetModified(false);
            _status.Text = $"Збережено о {DateTime.Now:T}.  " + _status.Text;
            return true;
        }
        catch (AccessDeniedException ex)
        {
            MessageBox.Show(this, $"Збереження ЗАБОРОНЕНО.\n\nПричина: {ex.Message}",
                "Доступ заборонено", MessageBoxButtons.OK, MessageBoxIcon.Stop);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Dialogs.Error(this, $"Не вдалося зберегти файл:\n{ex.Message}");
        }
        return false;
    }

    private void SetModified(bool modified)
    {
        _modified = modified;
        _status.Text = $"{_resource.FileName}   |   {(_modified ? "є незбережені зміни" : "без змін")}   |   " +
                       $"символів: {_textBox.TextLength}   |   права: " +
                       (ReadOnlyMode ? "лише читання" : "читання та редагування (перегляд, редагування, збереження)");
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_modified)
            return;

        var answer = MessageBox.Show(this, "Документ змінено. Зберегти зміни?", Text,
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (answer == DialogResult.Cancel || (answer == DialogResult.Yes && !Save()))
            e.Cancel = true;
    }
}
