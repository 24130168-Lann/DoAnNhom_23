using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module2.Enums;
using DoAnNhom23.Module2.Services;

namespace CanariaHotel;

internal sealed class Module2Context
{
    public Module2Context(VaiTro vaiTro, long taiKhoanId, long? datPhongGioiHan)
    {
        VaiTro = vaiTro; TaiKhoanId = taiKhoanId; DatPhongGioiHan = datPhongGioiHan;
    }
    public VaiTro VaiTro { get; }
    public long TaiKhoanId { get; }
    // Với khách: id đặt phòng đã xác thực AC-01; Nhân viên/Chủ: null (thấy tất cả)
    public long? DatPhongGioiHan { get; }
    public Action<string>? MoHoaDon { get; set; }

    public bool ChoPhep(ChucNang c) => PhanQuyenService.ChoPhepTrenDatPhong(VaiTro, c, DatPhongGioiHan.HasValue);
}

internal abstract class ManHinhBase : UserControl
{
    protected readonly Module2Context Ctx;
    protected readonly Panel NoiDung = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Page };
    private readonly TableLayoutPanel _rows;
    private readonly FlowLayoutPanel _actions;

    protected ManHinhBase(Module2Context ctx, string tieuDe, string moTa, string tieuDeTomTat)
    {
        Ctx = ctx;
        Dock = DockStyle.Fill;
        BackColor = Ui.Page;
        Font = new Font(Ui.FontName, 10F);
        DoubleBuffered = true;

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(32, 10, 32, 10),
            BackColor = Ui.Page, Margin = Padding.Empty
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 71F));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29F));

        // ----- bên trái: tiêu đề + nội dung -----
        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Ui.Page,
            Padding = new Padding(10, 0, 22, 0), Margin = Padding.Empty
        };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var heading = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Page };
        var title = Ui.MakeLabel(tieuDe, 22F, Ui.Navy, true);
        title.Font = new Font(Ui.SerifName, 22F, FontStyle.Bold);
        title.Location = new Point(2, 7); title.Size = new Size(700, 43); title.TextAlign = ContentAlignment.MiddleLeft;
        var sub = Ui.MakeLabel(moTa, 10.3F, Ui.NavyMuted, false);
        sub.Location = new Point(4, 54); sub.Size = new Size(800, 27); sub.TextAlign = ContentAlignment.MiddleLeft;
        sub.AutoEllipsis = true;
        sub.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        heading.Resize += (_, _) => sub.Width = Math.Max(200, heading.ClientSize.Width - 8);
        heading.Controls.Add(title);
        heading.Controls.Add(sub);

        left.Controls.Add(heading, 0, 0);
        left.Controls.Add(NoiDung, 0, 1);
        body.Controls.Add(left, 0, 0);

        // ----- bên phải: bảng tóm tắt -----
        var host = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(8, 3, 0, 0) };
        var card = Ui.CreateCard(16);
        card.Padding = new Padding(12);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.White, Margin = Padding.Empty };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150F));

        var caption = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Navy, Margin = new Padding(0, 0, 0, 6) };
        caption.SizeChanged += (_, _) => Ui.ApplyRoundedRegion(caption, 10);
        var capLabel = Ui.MakeLabel(tieuDeTomTat, 14.5F, Color.White, true);
        capLabel.Font = new Font(Ui.SerifName, 14.5F, FontStyle.Bold);
        capLabel.Dock = DockStyle.Fill; capLabel.Padding = new Padding(12, 0, 0, 0); capLabel.TextAlign = ContentAlignment.MiddleLeft;
        caption.Controls.Add(capLabel);

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
        _rows = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, RowCount = 0, BackColor = Color.White, Margin = Padding.Empty
        };
        _rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        scroll.Controls.Add(_rows);

        _actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            BackColor = Color.White, Padding = new Padding(0, 8, 0, 0)
        };
        _actions.SizeChanged += (_, _) =>
        {
            foreach (Control c in _actions.Controls) c.Width = Math.Max(100, _actions.ClientSize.Width - c.Margin.Horizontal);
        };

        layout.Controls.Add(caption, 0, 0);
        layout.Controls.Add(scroll, 0, 1);
        layout.Controls.Add(_actions, 0, 2);
        card.Controls.Add(layout);
        host.Controls.Add(card);
        body.Controls.Add(host, 1, 0);

        Controls.Add(body);
    }

    public abstract void LamMoi();

    protected Label ThemDongTomTat(string ten, string giaTri = "—")
    {
        var cells = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White, Margin = Padding.Empty };
        cells.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        cells.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));

        var name = Ui.MakeLabel(ten, 9.4F, Ui.NavyMuted, false);
        name.Dock = DockStyle.Fill; name.TextAlign = ContentAlignment.MiddleLeft; name.AutoEllipsis = true;
        var value = Ui.MakeLabel(giaTri, 9.6F, Ui.Navy, true);
        value.Dock = DockStyle.Fill; value.TextAlign = ContentAlignment.MiddleRight; value.AutoEllipsis = true;
        value.Padding = new Padding(2, 0, 3, 0);
        cells.Controls.Add(name, 0, 0);
        cells.Controls.Add(value, 1, 0);

        var row = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = Padding.Empty };
        row.Controls.Add(cells);
        var divider = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Ui.Border };
        row.Controls.Add(divider);
        divider.BringToFront();

        _rows.RowStyles.Add(new RowStyle(SizeType.Absolute, 43F));
        _rows.RowCount = _rows.RowStyles.Count;
        _rows.Controls.Add(row, 0, _rows.RowCount - 1);
        return value;
    }

    protected Button ThemNutTomTat(string text, bool primary, EventHandler onClick)
    {
        var b = Ui.MakeButton(text, primary, primary ? 12.5F : 11F);
        b.Height = 46;
        b.Margin = new Padding(0, 0, 0, 8);
        b.Width = Math.Max(100, _actions.ClientSize.Width);
        b.Click += onClick;
        _actions.Controls.Add(b);
        return b;
    }

    // Bọc thao tác: lỗi nghiệp vụ hiện thông báo, không làm sập ứng dụng
    protected void ChayAnToan(Action a)
    {
        try { a(); }
        catch (UnauthorizedAccessException ex) { Ui.Canh(ex.Message); }
        catch (Exception ex) { Ui.Loi(ex.Message); }
    }
}