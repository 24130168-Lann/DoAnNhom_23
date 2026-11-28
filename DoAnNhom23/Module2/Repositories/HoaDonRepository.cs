using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module2.Enums;
using DoAnNhom23.Module2.Results;

namespace DoAnNhom23.Module2.Repositories;

// Bảng HOA_DON (CO-04, CO-05, CO-06, CO-08). Trả về KetQuaHoaDon để dùng chung với các service.
public static class HoaDonRepository
{
    // KetQuaHoaDon cần thêm ma_dat_phong, tien_coc (suy ra cọc giữ) và lệnh hoàn trên DAT_PHONG
    private const string SelectSql = @"
        SELECT h.ma_hoa_don, h.thoi_diem_lap, h.tong_tien_phong, h.tong_tien_dich_vu,
               h.tien_coc_con_lai, h.so_tien_con_lai, h.trang_thai, h.thoi_diem_thanh_toan,
               d.ma_dat_phong, d.tien_coc,
               d.tien_coc_hoan, d.ma_hoan_coc, d.thoi_diem_hoan_coc, d.noi_dung_hoan_coc,
               d.tk_hoan_ten, d.tk_hoan_so, d.tk_hoan_ngan_hang
        FROM HOA_DON h JOIN DAT_PHONG d ON d.id = h.dat_phong_id ";

    public static KetQuaHoaDon? TimTheoDatPhongId(SqliteConnection conn, long datPhongId)
        => TimMot(conn, "WHERE h.dat_phong_id = $v", datPhongId);

    public static KetQuaHoaDon? TimTheoMaHoaDon(SqliteConnection conn, string maHoaDon)
        => TimMot(conn, "WHERE h.ma_hoa_don = $v", maHoaDon);

    public static KetQuaHoaDon? TimTheoMaDatPhong(SqliteConnection conn, string maDatPhong)
        => TimMot(conn, "WHERE d.ma_dat_phong = $v", maDatPhong);

    // CO-08: CHO_THANH_TOAN và còn phải thu > 0, mới lập nhất trước
    public static List<KetQuaHoaDon> LayChuaThanhToan(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = SelectSql +
            "WHERE h.trang_thai = 'CHO_THANH_TOAN' AND h.so_tien_con_lai > 0 ORDER BY h.thoi_diem_lap DESC, h.id DESC";
        using var r = cmd.ExecuteReader();
        var ds = new List<KetQuaHoaDon>();
        while (r.Read()) ds.Add(DocMotDong(r));
        return ds;
    }

    // CO-04: INSERT HOA_DON. Nếu so_tien_con_lai < 0, caller PHẢI đã gọi DatPhongHoaDonRepository.GhiLenhHoan trước.
    // Trigger trg_hoa_don_after_insert_close_booking sẽ chuyển DAT_PHONG DANG_O -> DA_TRA trong cùng statement.
    // dat_phong_id UNIQUE chống lập trùng; vi phạm sẽ ném SqliteException để caller rollback.
    public static long Them(SqliteConnection conn, KetQuaHoaDon h)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"INSERT INTO HOA_DON
            (ma_hoa_don, dat_phong_id, thoi_diem_lap, tong_tien_phong, tong_tien_dich_vu,
             tien_coc_con_lai, so_tien_con_lai, trang_thai, thoi_diem_thanh_toan)
            VALUES ($ma, (SELECT id FROM DAT_PHONG WHERE ma_dat_phong = $madp), $tl, $tp, $dv,
                    $coc, $con, $tt, $ttt);
            SELECT last_insert_rowid();";
        cmd.Them("$ma", h.MaHoaDon);
        cmd.Them("$madp", h.MaDatPhong);
        cmd.ThemGio("$tl", h.ThoiDiemLap);
        cmd.Them("$tp", h.TongTienPhong);
        cmd.Them("$dv", h.TongTienDichVu);
        cmd.Them("$coc", h.TienCocConLai);
        cmd.Them("$con", h.SoTienConLai);
        cmd.Them("$tt", h.TrangThai.ToString());
        cmd.ThemGio("$ttt", h.ThoiDiemThanhToan);
        return (long)cmd.ExecuteScalar()!;
    }

    // CO-05: CHO_THANH_TOAN -> DA_THANH_TOAN đúng một lần.
    // Trả false nếu hóa đơn đã thanh toán / không còn dương => bấm lặp không ghi nhận lần hai (IT-11).
    public static bool DanhDauDaThanhToan(SqliteConnection conn, string maHoaDon, DateTime thoiDiem)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"UPDATE HOA_DON
            SET trang_thai = 'DA_THANH_TOAN', thoi_diem_thanh_toan = $td
            WHERE ma_hoa_don = $ma AND trang_thai = 'CHO_THANH_TOAN' AND so_tien_con_lai > 0";
        cmd.ThemGio("$td", thoiDiem);
        cmd.Them("$ma", maHoaDon);
        return cmd.ExecuteNonQuery() == 1;
    }

    private static KetQuaHoaDon? TimMot(SqliteConnection conn, string where, object giaTri)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = SelectSql + where;
        cmd.Them("$v", giaTri);
        using var r = cmd.ExecuteReader();
        return r.Read() ? DocMotDong(r) : null;
    }

    internal static KetQuaHoaDon DocMotDong(SqliteDataReader r)
    {
        long tongPhong = r.Long("tong_tien_phong");
        long tongDv = r.Long("tong_tien_dich_vu");
        long cocConLai = r.Long("tien_coc_con_lai");
        long conLai = r.Long("so_tien_con_lai");
        long tienCoc = r.Long("tien_coc");
        long tongCong = tongPhong + tongDv;

        LenhHoanCoc? lenh = null;
        string? maHoan = r.ChuoiNull("ma_hoan_coc");
        if (maHoan != null)
            lenh = new LenhHoanCoc(
                maHoan,
                r.Long("tien_coc_hoan"),
                r.ThoiGian("thoi_diem_hoan_coc"),
                r.ChuoiNull("noi_dung_hoan_coc") ?? "",
                r.ChuoiNull("tk_hoan_ten") ?? "",
                r.ChuoiNull("tk_hoan_so") ?? "",
                r.ChuoiNull("tk_hoan_ngan_hang") ?? "");

        return new KetQuaHoaDon(
            MaHoaDon: r.Chuoi("ma_hoa_don"),
            MaDatPhong: r.Chuoi("ma_dat_phong"),
            ThoiDiemLap: r.ThoiGian("thoi_diem_lap"),
            TongTienPhong: tongPhong,
            TongTienDichVu: tongDv,
            TongCong: tongCong,
            CocGiuLai: tienCoc - cocConLai,                 // tien_coc - tien_coc_con_lai (HD-03)
            TienCocConLai: cocConLai,
            TienCocCanTru: Math.Min(tongCong, cocConLai),   // 7.2: MIN(tong_cong, tien_coc_con_lai)
            SoTienConLai: conLai,
            SoTienHoan: Math.Max(0, -conLai),
            TrangThai: r.Enum<TrangThaiHoaDon>("trang_thai"),
            ThoiDiemThanhToan: r.ThoiGianNull("thoi_diem_thanh_toan"),
            LenhHoan: lenh);
    }
}