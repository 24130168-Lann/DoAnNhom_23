using DoAnNhom23.Data;
using DoAnNhom23.Module2.Repositories;

namespace CanariaHotel;

internal sealed class ManHinhHoaDonChuaThanhToan : ManHinhBase
{
    private readonly DataGridView _grid = new DataGridView();
    private readonly Label _sSo, _sTong;

    public ManHinhHoaDonChuaThanhToan(Module2Context ctx)
        : base(ctx, "Hóa đơn chưa thanh toán", "Danh sách hóa đơn còn số tiền phải thu, mới lập nhất trước. Nhấp đúp để mở hóa đơn.",
            "Tổng hợp công nợ")
    {
        foreach (var (n, h) in new[] { ("hd", "Mã hóa đơn"), ("dp", "Mã đặt phòng"), ("ten", "Người đặt"),
                     ("sdt", "Điện thoại"), ("tien", "Số phải thu"), ("lap", "Thời điểm lập") })
            _grid.Columns.Add(n, h);
        NoiDung.Controls.Add(Ui.BocGrid(_grid));
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) MoDong(); };

        _sSo = ThemDongTomTat("Số hóa đơn", "0");
        _sTong = ThemDongTomTat("Tổng phải thu", Ui.Tien(0));
        ThemNutTomTat("Mở hóa đơn", true, (_, _) => MoDong());
        ThemNutTomTat("Tải lại", false, (_, _) => LamMoi());
    }

    public override void LamMoi()
    {
        ChayAnToan(() =>
        {
            using var conn = Db.MoKetNoi();
            var ds = Module2Repository.LayHoaDonChuaThanhToan(conn);
            _grid.Rows.Clear();
            foreach (var d in ds)
            {
                int i = _grid.Rows.Add(d.HoaDon.MaHoaDon, d.HoaDon.MaDatPhong, d.NguoiDat, d.SoDienThoai ?? "—",
                    Ui.Tien(d.HoaDon.SoTienConLai), d.HoaDon.ThoiDiemLap.ToString("HH:mm dd/MM/yyyy"));
                _grid.Rows[i].Tag = d.HoaDon.MaDatPhong;
            }
            _sSo.Text = ds.Count.ToString();
            _sTong.Text = Ui.Tien(ds.Sum(x => x.HoaDon.SoTienConLai));
        });
    }

    private void MoDong()
    {
        if (_grid.CurrentRow?.Tag is string ma) Ctx.MoHoaDon?.Invoke(ma);
        else Ui.Canh("Vui lòng chọn một hóa đơn.");
    }
}