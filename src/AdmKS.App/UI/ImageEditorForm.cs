// ============================================================================
// Файл: UI/ImageEditorForm.cs
// Призначення: ПЕРЕГЛЯД, РЕДАГУВАННЯ ТА ЗБЕРЕЖЕННЯ ГРАФІЧНОГО ФАЙЛУ (Лаб. №2).
//
//   • зображення читається через монітор звернень (ReadImage): без права
//     на перегляд вікно не відкривається;
//   • редагування: малювання пером мишею, поворот на 90°, віддзеркалення,
//     відтінки сірого, додавання напису, скасування змін;
//   • «Зберегти» — запис через монітор (WriteImage) з повторною перевіркою права;
//   • режим «ЛИШЕ ЧИТАННЯ»: якщо рівень користувача на один нижчий за мітку,
//     зображення лише показується — інструменти, перо і «Зберегти» вимкнені;
//   • угорі — кольорова смуга з міткою конфіденційності.
// ============================================================================

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using AdmKS.Models;
using AdmKS.Services;

namespace AdmKS.UI;

/// <summary>Простий графічний редактор ресурсу з перевіркою прав при кожному зверненні.</summary>
public sealed class ImageEditorForm : Form
{
    private readonly AccessControlService _access;
    private readonly string _userName;
    private readonly Resource _resource;

    private Bitmap _image;
    private readonly PictureBox _picture = new() { SizeMode = PictureBoxSizeMode.AutoSize, Cursor = Cursors.Cross };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private Color _penColor = Color.Red;
    private Point? _lastPoint;
    private bool _modified;

    /// <exception cref="AccessDeniedException">Користувач не має права на перегляд.</exception>
    public ImageEditorForm(AccessControlService access, string userName, Resource resource)
    {
        _access = access;
        _userName = userName;
        _resource = resource;

        // Перехоплення звернення «перегляд».
        _image = access.ReadImage(userName, resource.FileName);
        _picture.Image = _image;

        // Право «редагування і збереження» є лише при повному доступі; інакше — режим перегляду.
        ReadOnlyMode = !access.CheckAccess(userName, resource.FileName, AccessOperation.Write).Allowed;
        if (ReadOnlyMode)
            _picture.Cursor = Cursors.Default;

        Text = $"{resource.FileName} [{resource.Label.ToDisplayName()}] — " +
               (ReadOnlyMode ? "Перегляд (лише читання)" : "Графічний редактор");
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        Size = new Size(820, 520);

        var canvas = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.FromArgb(236, 239, 241), Padding = new Padding(10) };
        canvas.Controls.Add(_picture);
        _picture.Location = new Point(10, 10);

        // Малювання пером: натиснути ліву кнопку миші й вести.
        _picture.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left && !ReadOnlyMode) _lastPoint = e.Location; };
        _picture.MouseMove += (_, e) =>
        {
            if (_lastPoint is { } from && e.Button == MouseButtons.Left)
            {
                DrawLine(from, e.Location);
                _lastPoint = e.Location;
            }
        };
        _picture.MouseUp += (_, _) => _lastPoint = null;

        var tools = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
        tools.Items.Add(new ToolStripLabel("Перо: ліва кнопка миші"));
        tools.Items.Add(new ToolStripButton("Колір пера…", null, (_, _) => ChoosePenColor()));
        tools.Items.Add(new ToolStripSeparator());
        tools.Items.Add(new ToolStripButton("Повернути 90°", null, (_, _) => RotateRight()));
        tools.Items.Add(new ToolStripButton("Віддзеркалити", null, (_, _) => FlipHorizontal()));
        tools.Items.Add(new ToolStripButton("Відтінки сірого", null, (_, _) => ToGrayscale()));
        tools.Items.Add(new ToolStripButton("Додати напис…", null, (_, _) => AskCaption()));
        tools.Items.Add(new ToolStripSeparator());
        tools.Items.Add(new ToolStripButton("Скасувати зміни", null, (_, _) => Reload()));
        if (ReadOnlyMode)
        {
            // Лише читання: усі інструменти редагування вимкнені.
            foreach (ToolStripItem item in tools.Items)
                item.Enabled = false;
            tools.Items[0].Text = "Режим перегляду: редагування заборонено";
        }

        var saveButton = new Button { Text = "Зберегти", Enabled = !ReadOnlyMode };
        var closeButton = new Button { Text = "Закрити", DialogResult = DialogResult.Cancel };
        saveButton.Click += (_, _) => Save();
        var buttons = Dialogs.CreateButtonRow(saveButton, closeButton);
        buttons.Dock = DockStyle.Bottom;
        buttons.Padding = new Padding(8);

        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(_status);

        Controls.Add(canvas);
        Controls.Add(tools);
        Controls.Add(Dialogs.CreateLabelBanner(resource.FileName, resource.Label, userName, ReadOnlyMode));
        Controls.Add(buttons);
        Controls.Add(statusStrip);
        CancelButton = closeButton;

        FormClosing += OnFormClosing;
        FormClosed += (_, _) => _image.Dispose();
        SetModified(false);
    }

    /// <summary>true — користувач має лише право читання (рівень на один нижчий за мітку).</summary>
    public bool ReadOnlyMode { get; }

    // ---------------- Операції редагування ----------------

    /// <summary>Малює відрізок пером поточного кольору.</summary>
    public void DrawLine(Point from, Point to)
    {
        using (var g = Graphics.FromImage(_image))
        using (var pen = new Pen(_penColor, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.DrawLine(pen, from, to);
        }
        Changed();
    }

    /// <summary>Поворот зображення на 90° за годинниковою стрілкою.</summary>
    public void RotateRight()
    {
        _image.RotateFlip(RotateFlipType.Rotate90FlipNone);
        Changed();
    }

    /// <summary>Віддзеркалення по горизонталі.</summary>
    public void FlipHorizontal()
    {
        _image.RotateFlip(RotateFlipType.RotateNoneFlipX);
        Changed();
    }

    /// <summary>Перетворення у відтінки сірого (через матрицю кольорів).</summary>
    public void ToGrayscale()
    {
        var gray = new Bitmap(_image.Width, _image.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(gray))
        using (var attributes = new ImageAttributes())
        {
            attributes.SetColorMatrix(new ColorMatrix(
            [
                [0.30f, 0.30f, 0.30f, 0, 0],
                [0.59f, 0.59f, 0.59f, 0, 0],
                [0.11f, 0.11f, 0.11f, 0, 0],
                [0, 0, 0, 1, 0],
                [0, 0, 0, 0, 1],
            ]));
            g.DrawImage(_image, new Rectangle(0, 0, gray.Width, gray.Height),
                0, 0, _image.Width, _image.Height, GraphicsUnit.Pixel, attributes);
        }
        ReplaceImage(gray);
        Changed();
    }

    /// <summary>Додає текстовий напис у лівому нижньому куті зображення.</summary>
    public void AddCaption(string caption)
    {
        using (var g = Graphics.FromImage(_image))
        using (var font = new Font("Segoe UI", 14F, FontStyle.Bold))
        using (var brush = new SolidBrush(_penColor))
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            var size = g.MeasureString(caption, font);
            g.DrawString(caption, font, brush, 8, _image.Height - size.Height - 8);
        }
        Changed();
    }

    private void AskCaption()
    {
        string? caption = Dialogs.Prompt(this, "Додати напис", "Текст напису:");
        if (!string.IsNullOrWhiteSpace(caption))
            AddCaption(caption);
    }

    private void ChoosePenColor()
    {
        using var dialog = new ColorDialog { Color = _penColor };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _penColor = dialog.Color;
    }

    /// <summary>Скасування змін: зображення читається з файлу заново (знову через монітор).</summary>
    private void Reload()
    {
        try
        {
            ReplaceImage(_access.ReadImage(_userName, _resource.FileName));
            SetModified(false);
        }
        catch (AccessDeniedException ex)
        {
            MessageBox.Show(this, $"Перегляд ЗАБОРОНЕНО.\n\nПричина: {ex.Message}", "Доступ заборонено",
                MessageBoxButtons.OK, MessageBoxIcon.Stop);
        }
    }

    /// <summary>Зберігає зображення через монітор звернень. true — збережено.</summary>
    public bool Save()
    {
        try
        {
            _access.WriteImage(_userName, _resource.FileName, _image);
            SetModified(false);
            _status.Text = $"Збережено о {DateTime.Now:T}.  " + _status.Text;
            return true;
        }
        catch (AccessDeniedException ex)
        {
            MessageBox.Show(this, $"Збереження ЗАБОРОНЕНО.\n\nПричина: {ex.Message}", "Доступ заборонено",
                MessageBoxButtons.OK, MessageBoxIcon.Stop);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException)
        {
            Dialogs.Error(this, $"Не вдалося зберегти файл:\n{ex.Message}");
        }
        return false;
    }

    // ---------------- Службові функції ----------------

    private void ReplaceImage(Bitmap image)
    {
        var old = _image;
        _image = image;
        _picture.Image = _image;
        old.Dispose();
    }

    private void Changed()
    {
        _picture.Image = _image; // оновлює розмір PictureBox після повороту
        _picture.Invalidate();
        SetModified(true);
    }

    private void SetModified(bool modified)
    {
        _modified = modified;
        _status.Text = $"{_resource.FileName}   |   {_image.Width}×{_image.Height}   |   " +
                       $"{(_modified ? "є незбережені зміни" : "без змін")}   |   права: " +
                       (ReadOnlyMode ? "лише читання" : "читання та редагування (перегляд, редагування, збереження)");
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_modified)
            return;

        var answer = MessageBox.Show(this, "Зображення змінено. Зберегти зміни?", Text,
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (answer == DialogResult.Cancel || (answer == DialogResult.Yes && !Save()))
            e.Cancel = true;
    }
}
