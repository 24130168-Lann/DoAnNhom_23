using DoAnNhom23.Data;
using DoAnNhom23.Module2.Models;
using DoAnNhom23.Module2.Repositories;

namespace CanariaHotel;

internal sealed partial class ManHinhGoiDichVu : ManHinhBase
{
    private readonly ComboBox _cboPhong = Ui.MakeCombo();
    private readonly DataGridView _grid = new DataGridView();
    private readonly Label _sPhong, _sNguoi, _sSoDong, _sTong;

    public ManHinhGoiDichVu(Module2Context ctx)
        : base(ctx, "Gọi dịch vụ", "Nhân viên ghi nhận dịch vụ phát sinh vào phòng đang ở; đơn giá được chụp tại thời điểm gọi.",
               "Thông tin gọi dịch vụ")
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Ui.Page, Margin = Padding.Empty };
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        t.Controls.Add(Ui.DongChon("Chọn phòng đang ở", _cboPhong), 0, 0);

        _grid.Columns.Add("ten", "Dịch vụ");
        _grid.Columns.Add("dv", "Đơn vị");
        _grid.Columns.Add("gia", "Đơn giá");
        _grid.Columns.Add("sl", "Số lượng (1–99)");
        t.Controls.Add(Ui.BocGrid(_grid), 0, 1);
        _grid.ReadOnly = false;
        foreach (DataGridViewColumn c in _grid.Columns) c.ReadOnly = c.Name != "sl";
        _grid.Columns["sl"]!.DefaultCellStyle.BackColor = Ui.SelectedFill;
        _grid.Columns["sl"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        NoiDung.Controls.Add(t);

        _sPhong = ThemDongTomTat("Phòng", "Chưa chọn");
        _sNguoi = ThemDongTomTat("Người đặt");
        _sSoDong = ThemDongTomTat("Số dịch vụ đã chọn", "0");
        _sTong = ThemDongTomTat("Tổng tạm tính", Ui.Tien(0));

        ThemNutTomTat("Xác nhận ghi nhận", true, (_, _) => ChayAnToan(XacNhan));
        ThemNutTomTat("Đặt lại số lượng", false, (_, _) => DatLaiSoLuong());

        _cboPhong.SelectedIndexChanged += (_, _) => CapNhatPhong();
        _grid.CellEndEdit += (_, _) => TinhTong();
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

            _grid.Rows.Clear();
            foreach (var dv in Module2Repository.LayDichVuDangBan(conn))
            {
                int i = _grid.Rows.Add(dv.Ten, dv.DonVi ?? "", Ui.Tien(dv.DonGia), "");
                _grid.Rows[i].Tag = dv;
            }
            CapNhatPhong();
            TinhTong();
        });
    }

    private void CapNhatPhong()
    {
        if (_cboPhong.SelectedItem is PhongLuuTru p) { _sPhong.Text = $"P.{p.SoPhong} · {p.TenLoai}"; _sNguoi.Text = p.TenNguoiDat; }
        else { _sPhong.Text = "Chưa chọn"; _sNguoi.Text = "—"; }
    }

    private void DatLaiSoLuong()
    {
        foreach (DataGridViewRow r in _grid.Rows) r.Cells["sl"].Value = "";
        TinhTong();
    }

    private List<(long dichVuId, int soLuong)>? DocLuaChon(bool baoLoi, out long tong)
    {
        tong = 0;
        var chon = new List<(long, int)>();
        foreach (DataGridViewRow r in _grid.Rows)
        {
            var dv = (DichVu)r.Tag!;
            var txt = Convert.ToString(r.Cells["sl"].Value)?.Trim();
            if (string.IsNullOrEmpty(txt) || txt == "0") continue;
            if (!int.TryParse(txt, out int n))
            {
                if (baoLoi) Ui.Canh($"Số lượng của \"{dv.Ten}\" phải là số nguyên từ 1 đến 99.");
                return null;
            }
            chon.Add((dv.Id, n));
            tong += n * dv.DonGia;
        }
        return chon;
    }

    private void TinhTong()
    {
        var chon = DocLuaChon(false, out long tong);
        _sSoDong.Text = chon?.Count.ToString() ?? "—";
        _sTong.Text = chon == null ? "Số lượng chưa hợp lệ" : Ui.Tien(tong);
    }

    private void XacNhan()
    {
        if (_cboPhong.SelectedItem is not PhongLuuTru p) { Ui.Canh("Vui lòng chọn phòng đang ở."); return; }
        var chon = DocLuaChon(true, out long tong);
        if (chon == null) return;
        if (chon.Count == 0) { Ui.Canh("Chưa nhập số lượng cho dịch vụ nào."); return; }
        if (!Ui.Hoi($"Ghi nhận {chon.Count} dịch vụ cho phòng {p.SoPhong}?\nTổng tạm tính: {Ui.Tien(tong)}")) return;

        using var conn = Db.MoKetNoi();
        var kq = Module2Repository.GoiDichVu(conn, Ctx.VaiTro, Ctx.TaiKhoanId, p.ChiTietId, chon, DongHo.Bay());
        Ui.ThongTin($"Đã ghi nhận {kq.CacDong.Count} dòng dịch vụ cho phòng {p.SoPhong}.\nTổng: {Ui.Tien(kq.Tong)}");
        DatLaiSoLuong();
    }
}