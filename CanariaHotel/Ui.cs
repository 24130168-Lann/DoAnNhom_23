using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace CanariaHotel;

internal static class Ui
{
    public static readonly Color Navy = ColorTranslator.FromHtml("#183653");
    public static readonly Color NavyDark = ColorTranslator.FromHtml("#142B45");
    public static readonly Color NavyMuted = ColorTranslator.FromHtml("#687A91");
    public static readonly Color Border = ColorTranslator.FromHtml("#D9E3EF");
    public static readonly Color Page = ColorTranslator.FromHtml("#F4F7FB");
    public static readonly Color PaleBlue = ColorTranslator.FromHtml("#E8EEF6");
    public static readonly Color SelectedFill = ColorTranslator.FromHtml("#F7FAFE");
    public static readonly Color Danger = ColorTranslator.FromHtml("#A33A3A");
    public const string FontName = "Segoe UI";
    public const string SerifName = "Palatino Linotype";

    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    public static string Tien(long v) => v.ToString("N0", Vi) + "đ";
    public static string Gio(DateTime? t) => t.HasValue ? t.Value.ToString("HH:mm 'ngày' dd/MM/yyyy") : "—";

    // ---------- Hộp thoại ----------
    public static void ThongTin(string s) => MessageBox.Show(s, "Canaria Hotel", MessageBoxButtons.OK, MessageBoxIcon.Information);
    public static void Canh(string s) => MessageBox.Show(s, "Canaria Hotel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    public static void Loi(string s) => MessageBox.Show(s, "Không thực hiện được", MessageBoxButtons.OK, MessageBoxIcon.Error);
    public static bool Hoi(string s) =>
        MessageBox.Show(s, "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    // ---------- Control cơ bản ----------
    public static Label MakeLabel(string text, float size, Color color, bool bold) => new Label
    {
        Text = text,
        Font = new Font(FontName, size, bold ? FontStyle.Bold : FontStyle.Regular),
        ForeColor = color,
        BackColor = Color.Transparent,
        AutoSize = false,
        UseCompatibleTextRendering = false
    };

    public static Button MakeButton(string text, bool primary, float size = 12.5F)
    {
        var b = new Button
        {
            Text = text,
            BackColor = primary ? Navy : Color.White,
            ForeColor = primary ? Color.White : Navy,
            Font = new Font(primary ? SerifName : FontName, size, primary ? FontStyle.Bold : FontStyle.Regular),
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty,
            TextAlign = ContentAlignment.MiddleCenter
        };
        b.FlatAppearance.BorderColor = Navy;
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.MouseOverBackColor = primary ? ColorTranslator.FromHtml("#263E58") : ColorTranslator.FromHtml("#F0F3F7");
        b.FlatAppearance.MouseDownBackColor = ColorTranslator.FromHtml("#DCE4ED");
        return b;
    }

    public static ComboBox MakeCombo() => new ComboBox
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        FlatStyle = FlatStyle.Flat,
        Font = new Font(FontName, 10.7F),
        BackColor = Color.White,
        IntegralHeight = false,
        DropDownHeight = 240,
        Dock = DockStyle.Fill,
        Margin = new Padding(0, 6, 0, 6)
    };

    public static Control DongChon(string nhan, Control input)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Page, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190F));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        var l = MakeLabel(nhan, 10.7F, Navy, true);
        l.Dock = DockStyle.Fill;
        l.TextAlign = ContentAlignment.MiddleLeft;
        t.Controls.Add(l, 0, 0);
        t.Controls.Add(input, 1, 0);
        return t;
    }

    // ---------- Thẻ bo góc (giống CreateSelectableCard) ----------
    public static Panel CreateCard(int radius = 13)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(5) };
        card.SizeChanged += (_, _) => ApplyRoundedRegion(card, radius);
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = CreateRoundedRectangle(new Rectangle(1, 1, Math.Max(1, card.Width - 3), Math.Max(1, card.Height - 3)), radius);
            using var pen = new Pen(Border, 1.2F);
            e.Graphics.DrawPath(pen, path);
        };
        return card;
    }

    public static void ApplyRoundedRegion(Control control, int radius)
    {
        if (control.Width < 2 || control.Height < 2) return;
        using var path = CreateRoundedRectangle(new Rectangle(0, 0, control.Width, control.Height), radius);
        var old = control.Region;
        control.Region = new Region(path);
        old?.Dispose();
    }

    public static GraphicsPath CreateRoundedRectangle(Rectangle b, int radius)
    {
        int r = Math.Max(1, Math.Min(radius, Math.Min(b.Width, b.Height) / 2));
        int d = r * 2;
        var p = new GraphicsPath();
        p.AddArc(b.X, b.Y, d, d, 180, 90);
        p.AddArc(b.Right - d, b.Y, d, d, 270, 90);
        p.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
        p.AddArc(b.X, b.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // Bảng dữ liệu đặt trong thẻ, tông navy
    public static Panel BocGrid(DataGridView g)
    {
        g.Dock = DockStyle.Fill;
        g.BackgroundColor = Color.White;
        g.BorderStyle = BorderStyle.None;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = 38;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersDefaultCellStyle.BackColor = Navy;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Navy;
        g.ColumnHeadersDefaultCellStyle.Font = new Font(FontName, 10F, FontStyle.Bold);
        g.DefaultCellStyle.Font = new Font(FontName, 10F);
        g.DefaultCellStyle.ForeColor = Navy;
        g.DefaultCellStyle.SelectionBackColor = PaleBlue;
        g.DefaultCellStyle.SelectionForeColor = Navy;
        g.GridColor = Border;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.RowHeadersVisible = false;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.ReadOnly = true;
        g.MultiSelect = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.RowTemplate.Height = 34;
        var card = CreateCard();
        card.Padding = new Padding(6);
        card.Controls.Add(g);
        return card;
    }

    // ---------- Ảnh ----------
    public static Image? LoadAsset(string fileName)
    {
        var candidates = new List<string>();
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        candidates.Add(Path.Combine(baseDir, "Assets", fileName));
        candidates.Add(Path.Combine(Environment.CurrentDirectory, "Assets", fileName));
        DirectoryInfo? dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 5 && dir != null; i++)
        {
            candidates.Add(Path.Combine(dir.FullName, "Assets", fileName));
            dir = dir.Parent;
        }
        foreach (var path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(path)) continue;
            try { using var src = Image.FromFile(path); return new Bitmap(src); }
            catch { /* thử đường dẫn khác */ }
        }
        return null;
    }

    public static void DrawImageCover(Graphics g, Image image, Rectangle dest, float opacity)
    {
        if (dest.Width <= 0 || dest.Height <= 0) return;
        float ta = dest.Width / (float)dest.Height, ia = image.Width / (float)image.Height;
        Rectangle src;
        if (ia > ta) { int w = (int)(image.Height * ta); src = new Rectangle((image.Width - w) / 2, 0, w, image.Height); }
        else { int h = (int)(image.Width / ta); src = new Rectangle(0, (image.Height - h) / 2, image.Width, h); }
        using var attr = new ImageAttributes();
        attr.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Clamp(opacity, 0F, 1F) }, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
        g.DrawImage(image, dest, src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, attr);
    }

    // Header y hệt Module 1 (logo + tên + ảnh sảnh + slogan)
    public static Panel BuildHeader(string tagline)
    {
        Image? logoImage = LoadAsset("logoca.jpg");
        Image? banner = LoadAsset("sanhkhachsan-banner.jpg") ?? LoadAsset("sanhkhachsan.jpg");

        var header = new Panel { Name = "pnlHeaderCanaria", Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(30, 8, 30, 8) };
        header.Paint += (_, e) =>
        {
            e.Graphics.Clear(Color.White);
            e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (banner != null && header.Width > 520)
            {
                DrawImageCover(e.Graphics, banner, new Rectangle(390, 0, Math.Max(1, header.Width - 650), header.Height), 0.78F);
                using var leftFade = new LinearGradientBrush(new Rectangle(350, 0, 330, header.Height), Color.White,
                    Color.FromArgb(0, Color.White), LinearGradientMode.Horizontal);
                e.Graphics.FillRectangle(leftFade, 350, 0, 330, header.Height);
                using var rightFade = new LinearGradientBrush(new Rectangle(Math.Max(390, header.Width - 500), 0, 500, header.Height),
                    Color.FromArgb(0, Color.White), Color.FromArgb(210, Color.White), LinearGradientMode.Horizontal);
                e.Graphics.FillRectangle(rightFade, Math.Max(390, header.Width - 500), 0, 500, header.Height);
            }
        };

        var logo = new PictureBox { Size = new Size(82, 86), Location = new Point(24, 14), SizeMode = PictureBoxSizeMode.Zoom,
                                    BackColor = Color.Transparent, Image = logoImage };
        var brand = MakeLabel("Canaria", 34F, Navy, false);
        brand.Font = new Font(SerifName, 34F, FontStyle.Regular);
        brand.Location = new Point(118, 12); brand.Size = new Size(218, 48); brand.TextAlign = ContentAlignment.MiddleLeft;
        var sub = MakeLabel("B O U T I Q U E   H O T E L", 8.5F, NavyMuted, false);
        sub.Location = new Point(125, 62); sub.Size = new Size(220, 18); sub.TextAlign = ContentAlignment.MiddleLeft;
        var divider = new Panel { BackColor = ColorTranslator.FromHtml("#AEBED0"), Size = new Size(1, 72), Location = new Point(360, 24) };

        var tag = MakeLabel(tagline, 20F, Navy, false);
        tag.Font = new Font(SerifName, 20F, FontStyle.Italic);
        tag.Size = new Size(295, 78);
        tag.Location = new Point(Math.Max(390, header.ClientSize.Width - 325), 16);
        tag.TextAlign = ContentAlignment.MiddleCenter;
        tag.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        header.Resize += (_, _) => tag.Left = Math.Max(390, header.ClientSize.Width - tag.Width - 12);

        header.Controls.AddRange(new Control[] { logo, brand, sub, divider, tag });
        header.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Border });
        header.Disposed += (_, _) => { logo.Image = null; logoImage?.Dispose(); banner?.Dispose(); };
        return header;
    }
}