using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module2.Enums;
using DoAnNhom23.Module2.Repositories;

namespace CanariaHotel;

internal sealed partial class ManHinhDichVuDaGoi : ManHinhBase
{
    private readonly ComboBox _cboPhong = Ui.MakeCombo();
    private readonly DataGridView _grid = new DataGridView();
    private readonly TextBox _txtGhiChu = new TextBox();
    private readonly Label _sTrangThai, _sSoDong, _sTong, _sDaXoa;
    private readonly bool _choXoa;

    public ManHinhDichVuDaGoi(Module2Context ctx)
        : base(ctx, "Dịch vụ đã gọi", "Xem lịch sử dịch vụ của từng phòng. Chỉ Nhân viên/Chủ được xóa mềm dòng gọi nhầm khi phòng còn ở.",
               "Tổng hợp dịch vụ")
    {
        _choXoa = ctx.ChoPhep(ChucNang.CO02_XoaDichVu);

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Ui.Page, Margin = Padding.Empty };
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, _choXoa ? 56F : 0F));
        t.Controls.Add(Ui.DongChon("Chọn phòng", _cboPhong), 0, 0);

        foreach (var (n, h) in new[] { ("ten", "Dịch vụ"), ("sl", "SL"), ("gia", "Đơn giá"), ("tt", "Thành tiền"),
                                       ("td", "Thời điểm gọi"), ("st", "Trạng thái") })
            _grid.Columns.Add(n, h);
        t.Controls.Add(Ui.BocGrid(_grid), 0, 1);

        if (_choXoa)
        {
            var bar = Ui.DongChon("Ghi chú xóa (bắt buộc)", _txtGhiChu);
            _txtGhiChu.Font = new Font(Ui.FontName, 10.7F);
            _txtGhiChu.MaxLength = 200;
            _txtGhiChu.Dock = DockStyle.Fill;
            _txtGhiChu.Margin = new Padding(0, 10, 0, 10);
            t.Controls.Add(bar, 0, 2);
        }
        NoiDung.Controls.Add(t);

        _sTrangThai = ThemDongTomTat("Trạng thái phòng");
        _sSoDong = ThemDongTomTat("Dòng đang tính", "0");
        _sTong = ThemDongTomTat("Tổng dịch vụ đang tính", Ui.Tien(0));
        _sDaXoa = ThemDongTomTat("Dòng đã xóa mềm", "0");
        if (_choXoa) ThemNutTomTat("Xóa mềm dòng đã chọn", true, (_, _) => ChayAnToan(Xoa));
        ThemNutTomTat("Tải lại", false, (_, _) => TaiDong());

        _cboPhong.SelectedIndexChanged += (_, _) => TaiDong();
    }

    public override void LamMoi()
    {
        ChayAnToan(() =>
        {
            using var conn = Db.MoKetNoi();
            var phongs = Module2Repository.LayPhongLuuTru(conn, Ctx.DatPhongGioiHan, false);
            _cboPhong.Items.Clear();
            _cboPhong.Items.AddRange(phongs.Cast<object>().ToArray());
            if (_cboPhong.Items.Count > 0) _cboPhong.SelectedIndex = 0;
            else TaiDong();
        });
    }

    private void TaiDong()
    {
        _grid.Rows.Clear();
        if (_cboPhong.SelectedItem is not PhongLuuTru p)
        {
            _sTrangThai.Text = "—"; _sSoDong.Text = "0"; _sTong.Text = Ui.Tien(0); _sDaXoa.Text = "0";
            return;
        }
        ChayAnToan(() =>
        {
            using var conn = Db.MoKetNoi();
            bool nhanVien = Ctx.VaiTro != VaiTro.KHACH;   // khách chỉ thấy dòng chưa xóa
            var ds = Module2Repository.LayDichVuCuaDong(conn, p.ChiTietId, nhanVien);
            foreach (var d in ds)
            {
                string st = d.DaXoa ? $"Đã xóa ({Ui.Gio(d.ThoiDiemXoa)}): {d.GhiChuXoa}" : "Đang tính";
                int i = _grid.Rows.Add($"{d.Ten}{(string.IsNullOrEmpty(d.DonVi) ? "" : " (" + d.DonVi + ")")}", d.SoLuong,
                    Ui.Tien(d.DonGia), Ui.Tien(d.ThanhTien), d.ThoiDiem.ToString("HH:mm dd/MM"), st);
                _grid.Rows[i].Tag = d;
                if (d.DaXoa) { _grid.Rows[i].DefaultCellStyle.ForeColor = Ui.NavyMuted; _grid.Rows[i].DefaultCellStyle.Font = new Font(Ui.FontName, 10F, FontStyle.Strikeout); }
            }
            _sTrangThai.Text = p.DangO ? "Đang ở" : "Đã trả";
            _sSoDong.Text = ds.Count(x => !x.DaXoa).ToString();
            _sTong.Text = Ui.Tien(ds.Where(x => !x.DaXoa).Sum(x => x.ThanhTien));
            _sDaXoa.Text = nhanVien ? ds.Count(x => x.DaXoa).ToString() : "—";
        });
    }

    private void Xoa()
    {
        if (_grid.CurrentRow?.Tag is not DongDichVuHienThi d) { Ui.Canh("Vui lòng chọn một dòng dịch vụ."); return; }
        if (d.DaXoa) { Ui.Canh("Dòng này đã được xóa."); return; }
        if (string.IsNullOrWhiteSpace(_txtGhiChu.Text)) { Ui.Canh("Vui lòng nhập ghi chú xóa."); return; }
        if (!Ui.Hoi($"Xóa mềm \"{d.Ten}\" × {d.SoLuong} ({Ui.Tien(d.ThanhTien)})?")) return;

        using var conn = Db.MoKetNoi();
        Module2Repository.XoaMem(conn, Ctx.VaiTro, Ctx.TaiKhoanId, d.Id, _txtGhiChu.Text, DongHo.Bay());
        _txtGhiChu.Clear();
        TaiDong();
    }
}