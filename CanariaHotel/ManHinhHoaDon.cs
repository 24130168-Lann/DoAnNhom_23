using System.Drawing.Printing;
using System.Text;
using DoAnNhom23.Data;
using DoAnNhom23.Module2.Enums;
using DoAnNhom23.Module2.Repositories;
using DoAnNhom23.Module2.Services;

namespace CanariaHotel;

internal sealed partial class ManHinhHoaDon : ManHinhBase
{
    private readonly TextBox _txtMa = new TextBox();
    private readonly DataGridView _gridPhong = new DataGridView();
    private readonly DataGridView _gridDv = new DataGridView();
    private readonly Label _sMa, _sLap, _sNguoi, _sPhong, _sDv, _sTong, _sCoc, _sCanTru, _sPhaiTra, _sHoan, _sTrangThai, _sQr;
    private readonly Button _btnThanhToan, _btnIn;
    private ChiTietHoaDon? _hienTai;

    public ManHinhHoaDon(Module2Context ctx)
        : base(ctx, "Hóa đơn", "Nhập mã đặt phòng để xem hóa đơn. Số liệu lấy từ dữ liệu đã chốt, không phụ thuộc giá hiện hành.",
               "Chi tiết hóa đơn")
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Ui.Page, Margin = Padding.Empty };
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));

        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Ui.Page, Margin = Padding.Empty };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190F));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170F));
        var lbl = Ui.MakeLabel("Mã đặt phòng / hóa đơn", 10.7F, Ui.Navy, true);
        lbl.Dock = DockStyle.Fill; lbl.TextAlign = ContentAlignment.MiddleLeft;
        _txtMa.Font = new Font(Ui.FontName, 11F); _txtMa.Dock = DockStyle.Fill; _txtMa.Margin = new Padding(0, 9, 10, 9);
        _txtMa.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ChayAnToan(Tim); } };
        var btnTim = Ui.MakeButton("Xem hóa đơn", true, 11.5F);
        btnTim.Dock = DockStyle.Fill; btnTim.Margin = new Padding(0, 4, 0, 4);
        btnTim.Click += (_, _) => ChayAnToan(Tim);
        bar.Controls.Add(lbl, 0, 0); bar.Controls.Add(_txtMa, 1, 0); bar.Controls.Add(btnTim, 2, 0);
        t.Controls.Add(bar, 0, 0);

        foreach (var (n, h) in new[] { ("p", "Phòng"), ("l", "Loại phòng"), ("ci", "Check-in"), ("co", "Check-out"),
                                       ("tp", "Tiền phòng"), ("dv", "Tiền dịch vụ") })
            _gridPhong.Columns.Add(n, h);
        foreach (var (n, h) in new[] { ("p", "Phòng"), ("ten", "Dịch vụ"), ("sl", "SL"), ("gia", "Đơn giá"), ("tt", "Thành tiền") })
            _gridDv.Columns.Add(n, h);
        var cardP = Ui.BocGrid(_gridPhong); cardP.Margin = new Padding(0, 0, 0, 8);
        t.Controls.Add(cardP, 0, 1);
        t.Controls.Add(Ui.BocGrid(_gridDv), 0, 2);
        NoiDung.Controls.Add(t);

        _sMa = ThemDongTomTat("Mã hóa đơn");
        _sLap = ThemDongTomTat("Thời điểm lập");
        _sNguoi = ThemDongTomTat("Người đặt");
        _sPhong = ThemDongTomTat("Tổng tiền phòng");
        _sDv = ThemDongTomTat("Tổng tiền dịch vụ");
        _sTong = ThemDongTomTat("Tổng cộng");
        _sCoc = ThemDongTomTat("Cọc còn lại");
        _sCanTru = ThemDongTomTat("Cọc cấn trừ");
        _sPhaiTra = ThemDongTomTat("Khách phải trả");
        _sHoan = ThemDongTomTat("Hoàn cọc dư");
        _sTrangThai = ThemDongTomTat("Trạng thái");
        _sQr = ThemDongTomTat("Nội dung QR");

        _btnThanhToan = ThemNutTomTat("Mô phỏng: thanh toán thành công", true, (_, _) => ChayAnToan(ThanhToan));
        _btnIn = ThemNutTomTat("In hóa đơn", false, (_, _) => ChayAnToan(In));
        _btnThanhToan.Enabled = _btnIn.Enabled = false;
    }

    public override void LamMoi()
    {
        if (!string.IsNullOrWhiteSpace(_txtMa.Text)) ChayAnToan(Tim);
    }

    public void MoVoiMa(string ma)
    {
        _txtMa.Text = ma;
        ChayAnToan(Tim);
    }

    private void Tim()
    {
        string ma = _txtMa.Text.Trim();
        if (ma.Length == 0) { Ui.Canh("Vui lòng nhập mã đặt phòng."); return; }
        using var conn = Db.MoKetNoi();
        _hienTai = Module2Repository.LayChiTietHoaDon(conn, ma, Ctx.DatPhongGioiHan);
        if (_hienTai == null)
        {
            HienThi(null);
            Ui.ThongTin("Chưa có hóa đơn cho đặt phòng này (đặt phòng còn phòng đang ở hoặc chưa được xử lý no-show), " +
                        "hoặc mã không thuộc đặt phòng của bạn.");
            return;
        }
        HienThi(_hienTai);
    }

    private void HienThi(ChiTietHoaDon? c)
    {
        _gridPhong.Rows.Clear();
        _gridDv.Rows.Clear();
        _btnIn.Enabled = c != null;
        _btnThanhToan.Enabled = c?.HoaDon.CanThanhToan == true;
        if (c == null)
        {
            foreach (var l in new[] { _sMa, _sLap, _sNguoi, _sPhong, _sDv, _sTong, _sCoc, _sCanTru, _sPhaiTra, _sHoan, _sTrangThai, _sQr })
                l.Text = "—";
            return;
        }
        foreach (var p in c.Phongs)
            _gridPhong.Rows.Add(p.SoPhong, p.TenLoai, p.NoShow ? "Không đến (no-show)" : p.Checkin?.ToString("HH:mm dd/MM"),
                p.Checkout?.ToString("HH:mm dd/MM"), p.TienPhong is long a ? Ui.Tien(a) : "—", p.TienDichVu is long b ? Ui.Tien(b) : "—");
        foreach (var d in c.DichVus)
            _gridDv.Rows.Add(d.SoPhong, $"{d.Ten}{(string.IsNullOrEmpty(d.DonVi) ? "" : " (" + d.DonVi + ")")}", d.SoLuong,
                Ui.Tien(d.DonGia), Ui.Tien(d.ThanhTien));

        var h = c.HoaDon;
        _sMa.Text = h.MaHoaDon;
        _sLap.Text = h.ThoiDiemLap.ToString("HH:mm dd/MM/yyyy");
        _sNguoi.Text = c.NguoiDat;
        _sPhong.Text = Ui.Tien(h.TongTienPhong);
        _sDv.Text = Ui.Tien(h.TongTienDichVu);
        _sTong.Text = Ui.Tien(h.TongCong);
        _sCoc.Text = Ui.Tien(h.TienCocConLai);
        _sCanTru.Text = Ui.Tien(h.TienCocCanTru);
        _sPhaiTra.Text = Ui.Tien(h.SoTienPhaiTra);
        _sHoan.Text = h.SoTienHoan > 0 ? Ui.Tien(h.SoTienHoan) : "—";
        _sHoan.ForeColor = h.SoTienHoan > 0 ? Ui.Danger : Ui.Navy;
        _sTrangThai.Text = h.TrangThai == TrangThaiHoaDon.CHO_THANH_TOAN ? "Chờ thanh toán"
            : h.SoTienConLai < 0 ? "Đã hoàn cọc dư" : h.SoTienConLai == 0 ? "Đã tất toán" : $"Đã thanh toán {h.ThoiDiemThanhToan:HH:mm dd/MM}";
        _sQr.Text = ThanhToanHoaDonService.NoiDungQr(h) ?? (h.LenhHoan is { } lh ? $"Phiếu hoàn {lh.MaHoanCoc}" : "—");
    }

    private void ThanhToan()
    {
        if (_hienTai == null) return;
        if (!Ui.Hoi($"Mô phỏng thanh toán {Ui.Tien(_hienTai.HoaDon.SoTienPhaiTra)} cho hóa đơn {_hienTai.HoaDon.MaHoaDon}?")) return;
        using var conn = Db.MoKetNoi();
        var kq = Module2Repository.ThanhToan(conn, _hienTai.HoaDon.MaHoaDon, Ctx.DatPhongGioiHan, DongHo.Bay());
        Ui.ThongTin(kq.GhiNhanMoi ? "Thanh toán thành công." : "Hóa đơn đã được thanh toán trước đó, không ghi nhận lần hai.");
        Tim();
    }

    private string NoiDungIn()
    {
        var c = _hienTai!; var h = c.HoaDon;
        var sb = new StringBuilder();
        sb.AppendLine("CANARIA BOUTIQUE HOTEL").AppendLine("HÓA ĐƠN").AppendLine();
        sb.AppendLine($"Mã hóa đơn: {h.MaHoaDon}   Mã đặt phòng: {h.MaDatPhong}");
        sb.AppendLine($"Người đặt: {c.NguoiDat}   Lập lúc: {h.ThoiDiemLap:HH:mm dd/MM/yyyy}").AppendLine();
        sb.AppendLine("PHÒNG");
        foreach (var p in c.Phongs)
            sb.AppendLine($"  P.{p.SoPhong} ({p.TenLoai})  {(p.NoShow ? "no-show" : $"{p.Checkin:HH:mm dd/MM} → {p.Checkout:HH:mm dd/MM}")}  {(p.TienPhong is long a ? Ui.Tien(a) : "")}");
        sb.AppendLine().AppendLine("DỊCH VỤ");
        foreach (var d in c.DichVus) sb.AppendLine($"  P.{d.SoPhong}  {d.Ten} × {d.SoLuong}  {Ui.Tien(d.ThanhTien)}");
        sb.AppendLine().AppendLine($"Tổng tiền phòng:  {Ui.Tien(h.TongTienPhong)}");
        sb.AppendLine($"Tổng dịch vụ:     {Ui.Tien(h.TongTienDichVu)}");
        sb.AppendLine($"Tổng cộng:        {Ui.Tien(h.TongCong)}");
        sb.AppendLine($"Cọc còn lại:      {Ui.Tien(h.TienCocConLai)}  (cấn trừ {Ui.Tien(h.TienCocCanTru)})");
        sb.AppendLine(h.SoTienConLai > 0 ? $"KHÁCH PHẢI TRẢ:   {Ui.Tien(h.SoTienConLai)}"
            : h.SoTienConLai < 0 ? $"HOÀN CỌC DƯ:      {Ui.Tien(h.SoTienHoan)}" : "ĐÃ TẤT TOÁN");
        if (h.LenhHoan is { } lh) sb.AppendLine($"Mã hoàn: {lh.MaHoanCoc} · {lh.NoiDung}");
        return sb.ToString();
    }

    private void In()
    {
        if (_hienTai == null) return;
        string text = NoiDungIn();
        var doc = new PrintDocument();
        doc.PrintPage += (_, e) =>
        {
            using var f = new Font(Ui.FontName, 11F);
            e.Graphics?.DrawString(text, f, Brushes.Black, e.MarginBounds);
            e.HasMorePages = false;
        };
        using var dlg = new PrintPreviewDialog { Document = doc, Width = 900, Height = 760 };
        dlg.ShowDialog(FindForm());
    }
}