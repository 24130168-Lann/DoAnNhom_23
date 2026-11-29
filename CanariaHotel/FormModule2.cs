using System.Drawing.Drawing2D;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module2.Enums;

namespace CanariaHotel;

public partial class FormModule2 : UserControl
{
    private readonly Module2Context _ctx;
    private readonly Panel _content = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Page };
    private readonly List<(string Title, Func<ManHinhBase> Make)> _defs = new();
    private readonly List<ManHinhBase?> _screens = new();
    private readonly List<(Panel Circle, Label Label, Panel Underline)> _tabs = new();
    private int _active = -1;
    private int _idxHoaDon = -1;

    public event EventHandler? BackRequested;

    // Nhân viên/Chủ: datPhongGioiHan = null
    public FormModule2(VaiTro vaiTro, long taiKhoanId, long? datPhongGioiHan = null)
    {
        _ctx = new Module2Context(vaiTro, taiKhoanId, datPhongGioiHan) { MoHoaDon = MoHoaDon };
        Dock = DockStyle.Fill;
        BackColor = Ui.Page;
        Font = new Font(Ui.FontName, 10F);
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        void Them(string title, ChucNang q, Func<ManHinhBase> make)
        {
            if (!_ctx.ChoPhep(q)) return;
            if (title == "Hóa đơn") _idxHoaDon = _defs.Count;
            _defs.Add((title, make));
            _screens.Add(null);
        }
        Them("Gọi dịch vụ", ChucNang.CO01_GoiDichVu, () => new ManHinhGoiDichVu(_ctx));
        Them("Dịch vụ đã gọi", ChucNang.CO02_XemDichVu, () => new ManHinhDichVuDaGoi(_ctx));
        Them("Trả phòng", ChucNang.CO03_TraPhong, () => new ManHinhTraPhong(_ctx));
        Them("Hóa đơn", ChucNang.CO06_XemInHoaDon, () => new ManHinhHoaDon(_ctx));
        Them("Hóa đơn chưa thanh toán", ChucNang.CO08_HoaDonChuaThanhToan, () => new ManHinhHoaDonChuaThanhToan(_ctx));

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Ui.Page, Margin = Padding.Empty };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 108F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        root.Controls.Add(Ui.BuildHeader("Dịch vụ & trả phòng\nchu đáo hơn"), 0, 0);
        root.Controls.Add(BuildTabBar(), 0, 1);
        root.Controls.Add(_content, 0, 2);
        root.Controls.Add(BuildFooter(), 0, 3);
        Controls.Add(root);

        if (_defs.Count > 0) ChuyenDen(0);
        else _content.Controls.Add(new Label
        {
            Text = "Khách cần xác thực thông tin đặt phòng (AC-01) trước khi sử dụng chức năng này.",
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Ui.NavyMuted,
            Font = new Font(Ui.SerifName, 14F, FontStyle.Italic)
        });
    }

    private void MoHoaDon(string maDatPhong)
    {
        if (_idxHoaDon < 0) return;
        ChuyenDen(_idxHoaDon);
        (_screens[_idxHoaDon] as ManHinhHoaDon)?.MoVoiMa(maDatPhong);
    }

    private void ChuyenDen(int index)
    {
        if (index < 0 || index >= _defs.Count) return;
        _active = index;
        for (int i = 0; i < _tabs.Count; i++) CapNhatTab(i);

        var screen = _screens[index] ??= _defs[index].Make();
        _content.SuspendLayout();
        _content.Controls.Clear();
        screen.Dock = DockStyle.Fill;
        _content.Controls.Add(screen);
        _content.ResumeLayout();
        screen.LamMoi();
    }

    // Thanh tab
    private Control BuildTabBar()
    {
        var bar = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(60, 4, 40, 3) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, BackColor = Color.White, Margin = Padding.Empty };

        int n = Math.Max(1, _defs.Count);
        grid.ColumnCount = n + 1;
        for (int i = 0; i < n; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / n));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));

        for (int i = 0; i < _defs.Count; i++) grid.Controls.Add(CreateTab(i), i, 0);

        var backHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        var back = Ui.MakeButton("‹   Quay lại", false, 11F);
        back.Size = new Size(130, 40); back.Location = new Point(10, 8);
        back.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
        backHost.Controls.Add(back);
        grid.Controls.Add(backHost, n, 0);

        bar.Controls.Add(grid);
        return bar;
    }

    private Control CreateTab(int index)
    {
        var cell = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(2, 1, 4, 2), Cursor = Cursors.Hand };

        var circle = new Panel { Size = new Size(36, 36), Location = new Point(4, 9), BackColor = Color.Transparent, Tag = false };
        circle.Paint += (_, e) =>
        {
            bool active = circle.Tag is true;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var fill = new SolidBrush(active ? Ui.Navy : Color.White);
            using var outline = new Pen(active ? Ui.Navy : Ui.Border, 1.35F);
            e.Graphics.FillEllipse(fill, 1, 1, 33, 33);
            e.Graphics.DrawEllipse(outline, 1, 1, 33, 33);
            using var font = new Font(Ui.FontName, 11F, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, (index + 1).ToString(), font, new Rectangle(0, 0, 36, 36),
                active ? Color.White : Ui.Navy, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        var label = Ui.MakeLabel(_defs[index].Title, 10.6F, Ui.NavyMuted, false);
        label.Location = new Point(48, 4); label.Size = new Size(170, 42);
        label.TextAlign = ContentAlignment.MiddleLeft; label.AutoEllipsis = true;
        cell.Resize += (_, _) => label.Width = Math.Max(80, cell.ClientSize.Width - 54);

        var underline = new Panel { BackColor = Ui.Navy, Height = 2, Location = new Point(48, 50), Width = 120, Visible = false };

        cell.Controls.Add(circle); cell.Controls.Add(label); cell.Controls.Add(underline);
        foreach (Control c in new Control[] { cell, circle, label, underline })
        { c.Cursor = Cursors.Hand; c.Click += (_, _) => ChuyenDen(index); }

        _tabs.Add((circle, label, underline));
        return cell;
    }

    private void CapNhatTab(int i)
    {
        bool active = i == _active;
        var (circle, label, underline) = _tabs[i];
        circle.Tag = active;
        circle.Invalidate();
        label.ForeColor = active ? Ui.Navy : Ui.NavyMuted;
        label.Font = new Font(Ui.FontName, 10.6F, active ? FontStyle.Bold : FontStyle.Regular);
        underline.Visible = active;
    }

    private Control BuildFooter()
    {
        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Page, Padding = new Padding(34, 0, 34, 0) };
        footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Ui.Border });
        var note = Ui.MakeLabel("Dịch vụ do Nhân viên ghi nhận  ·  Tiền phòng tính theo thời gian lưu trú thực tế  ·  Thanh toán và hoàn cọc là mô phỏng",
            12.2F, Ui.Navy, false);
        note.Font = new Font(Ui.SerifName, 12.2F, FontStyle.Italic);
        note.Dock = DockStyle.Fill; note.TextAlign = ContentAlignment.MiddleCenter; note.AutoEllipsis = true;
        footer.Controls.Add(note);
        note.BringToFront();
        return footer;
    }
}