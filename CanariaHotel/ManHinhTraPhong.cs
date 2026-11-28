using DoAnNhom23.Data;
using DoAnNhom23.Module2.Repositories;

namespace CanariaHotel;

internal sealed partial class ManHinhTraPhong : ManHinhBase
{
    private readonly ComboBox _cboPhong = Ui.MakeCombo();
    private readonly Label _lblCachTinh;
    private readonly Label _sPhong, _sNguoi, _sNhan, _sTamTinh, _sHinhThuc, _sTienPhong, _sTienDv, _sTong, _sDon;
    private readonly Button _btnXacNhan;

    public ManHinhTraPhong(Module2Context ctx)
        : base(ctx, "Trả phòng", "Tạm tính chỉ để tham khảo; số tiền chính thức được tính lại tại thời điểm bấm xác nhận.",
               "Thông tin trả phòng")
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Ui.Page, Margin = Padding.Empty };
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        t.Controls.Add(Ui.DongChon("Chọn phòng đang ở", _cboPhong), 0, 0);

        var card = Ui.CreateCard();
        card.Padding = new Padding(22, 18, 22, 18);
        card.Margin = new Padding(0, 4, 0, 10);
        var heading = Ui.MakeLabel("Cách tính tạm thời", 14F, Ui.Navy, true);
        heading.Font = new Font(Ui.SerifName, 14F, FontStyle.Bold);
        heading.Dock = DockStyle.Top; heading.Height = 34;
        _lblCachTinh = Ui.MakeLabel("Chọn một phòng để xem tạm tính.", 11F, Ui.NavyMuted, false);
        _lblCachTinh.Dock = DockStyle.Top; _lblCachTinh.Height = 90;
        var note = Ui.MakeLabel(
            "• Cùng ngày lịch: tính theo giờ, tối đa bằng giá một đêm.\n" +
            "• Qua ngày: tính theo số đêm; trả sau giờ chuẩn chỉ phụ thu theo giờ trễ (tối đa một đêm).\n" +
            "• Sau khi trả, phòng chuyển sang trạng thái đang dọn.", 10.3F, Ui.NavyMuted, false);
        note.Dock = DockStyle.Top; note.Height = 80;
        card.Controls.Add(note);
        card.Controls.Add(_lblCachTinh);
        card.Controls.Add(heading);
        t.Controls.Add(card, 0, 1);
        NoiDung.Controls.Add(t);

        _sPhong = ThemDongTomTat("Phòng", "Chưa chọn");
        _sNguoi = ThemDongTomTat("Người đặt");
        _sNhan = ThemDongTomTat("Giờ nhận phòng");
        _sTamTinh = ThemDongTomTat("Thời điểm tạm tính");
        _sHinhThuc = ThemDongTomTat("Hình thức tính");
        _sTienPhong = ThemDongTomTat("Tiền phòng", Ui.Tien(0));
        _sTienDv = ThemDongTomTat("Tiền dịch vụ", Ui.Tien(0));
        _sTong = ThemDongTomTat("Tổng tạm tính", Ui.Tien(0));
        _sDon = ThemDongTomTat("Dọn xong dự kiến");

        _btnXacNhan = ThemNutTomTat("Xác nhận trả phòng", true, (_, _) => ChayAnToan(XacNhan));
        ThemNutTomTat("Tính lại tạm tính", false, (_, _) => TinhTam());

        _cboPhong.SelectedIndexChanged += (_, _) => TinhTam();
    }

    public override void LamMoi()
    {
        ChayAnToan(() =>
        {
            using var conn = Db.MoKetNoi();
            var phongs = Module2Repository.LayPhongLuuTru(conn, Ctx.DatPhongGioiHan, true);
            _cboPhong.Items.Clear();
            _cboPhong.Items.AddRange(phongs.Cast<object>().ToArray());
            if (_cboPhong.Items.Count > 0) _cboPhong.SelectedIndex = 0;
            else TinhTam();
        });
    }

    private void TinhTam()
    {
        if (_cboPhong.SelectedItem is not PhongLuuTru p)
        {
            _btnXacNhan.Enabled = false;
            _lblCachTinh.Text = "Không có phòng nào đang ở.";
            foreach (var l in new[] { _sNguoi, _sNhan, _sTamTinh, _sHinhThuc, _sDon }) l.Text = "—";
            _sPhong.Text = "Chưa chọn"; _sTienPhong.Text = _sTienDv.Text = _sTong.Text = Ui.Tien(0);
            return;
        }
        _btnXacNhan.Enabled = true;
        _sPhong.Text = $"P.{p.SoPhong} · {p.TenLoai}";
        _sNguoi.Text = p.TenNguoiDat;
        _sNhan.Text = p.CheckinThucTe.ToString("HH:mm dd/MM/yyyy");
        try
        {
            var now = DongHo.Bay();
            using var conn = Db.MoKetNoi();
            var kq = Module2Repository.TinhTraPhong(conn, p.ChiTietId, now);
            _sTamTinh.Text = now.ToString("HH:mm:ss dd/MM");
            _sHinhThuc.Text = kq.TienPhong.Hinhthuc == DoAnNhom23.Module2.Enums.HinhThucThue.TheoGio ? "Theo giờ" : "Theo đêm";
            _sTienPhong.Text = Ui.Tien(kq.TienPhong.TienPhong);
            _sTienDv.Text = Ui.Tien(kq.TienDichVu);
            _sTong.Text = Ui.Tien(kq.TongTien);
            _sDon.Text = kq.DonXongLuc.ToString("HH:mm dd/MM");
            _lblCachTinh.Text = kq.TienPhong.CachTinh;
        }
        catch (Exception ex)
        {
            _btnXacNhan.Enabled = false;
            _lblCachTinh.Text = ex.Message;
        }
    }

    private void XacNhan()
    {
        if (_cboPhong.SelectedItem is not PhongLuuTru p) { Ui.Canh("Vui lòng chọn phòng cần trả."); return; }
        if (!Ui.Hoi($"Xác nhận trả phòng {p.SoPhong} của {p.TenNguoiDat}?\nSố tiền sẽ được tính lại tại thời điểm xác nhận.")) return;

        using var conn = Db.MoKetNoi();
        var r = Module2Repository.TraPhong(conn, p.ChiTietId, DongHo.Bay());
        var t = r.TraPhong;
        Ui.ThongTin($"Đã trả phòng {p.SoPhong} lúc {Ui.Gio(t.CheckoutThucTe)}.\n\n" +
                    $"Tiền phòng: {Ui.Tien(t.TienPhong.TienPhong)}\nTiền dịch vụ: {Ui.Tien(t.TienDichVu)}\n" +
                    $"Tổng: {Ui.Tien(t.TongTien)}\nPhòng dọn xong lúc {t.DonXongLuc:HH:mm}.");

        if (r.HoaDon != null)
        {
            if (Ctx.MoHoaDon != null && Ui.Hoi($"Đặt phòng {r.MaDatPhong} đã đủ điều kiện và hóa đơn đã được lập.\nMở hóa đơn ngay?"))
            { Ctx.MoHoaDon(r.MaDatPhong); return; }
        }
        else Ui.ThongTin("Chưa lập hóa đơn: đặt phòng còn phòng đang ở hoặc chưa được xác nhận no-show.");
        LamMoi();
    }
}