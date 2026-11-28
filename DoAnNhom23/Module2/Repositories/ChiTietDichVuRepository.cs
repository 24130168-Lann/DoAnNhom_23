using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module2.Models;
using DoAnNhom23.Module2.Results;

namespace DoAnNhom23.Module2.Repositories;

// Bảng CHI_TIET_DICH_VU (CO-01, CO-02). Mọi hàm ghi phải gọi trong transaction của Application Service.
public static class ChiTietDichVuRepository
{
    private const string CacCot =
        @"id, chi_tiet_dat_phong_id, dich_vu_id, ten_dich_vu_luc_goi, don_vi_luc_goi, so_luong, don_gia,
          thoi_diem, tai_khoan_id, da_xoa, ghi_chu_xoa, tai_khoan_xoa_id, thoi_diem_xoa";

    // CO-02: Nhân viên/Chủ xem cả dòng đã xóa (kemDaXoa = true); khách chỉ xem dòng chưa xóa
    public static List<ChiTietDichVu> LayTheoDongPhong(SqliteConnection conn, long chiTietDatPhongId, bool kemDaXoa)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"SELECT {CacCot} FROM CHI_TIET_DICH_VU
                             WHERE chi_tiet_dat_phong_id = $ct {(kemDaXoa ? "" : "AND da_xoa = 0")}
                             ORDER BY thoi_diem, id";
        cmd.Them("$ct", chiTietDatPhongId);
        using var r = cmd.ExecuteReader();
        var ds = new List<ChiTietDichVu>();
        while (r.Read()) ds.Add(DocMotDong(r));
        return ds;
    }

    public static ChiTietDichVu? TimTheoId(SqliteConnection conn, long id)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT {CacCot} FROM CHI_TIET_DICH_VU WHERE id = $id";
        cmd.Them("$id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? DocMotDong(r) : null;
    }

    // Đầu vào cho TinhTienDichVuService.Tinh / TraPhongService.Tinh (DV-08)
    public static List<DongDichVu> LayDongTinhTien(SqliteConnection conn, long chiTietDatPhongId)
        => LayTheoDongPhong(conn, chiTietDatPhongId, kemDaXoa: true)
            .Select(d => new DongDichVu(d.TenDichVuLucGoi, d.SoLuong, d.DonGia, d.DaXoa))
            .ToList();

    // Tổng thành tiền các dòng chưa xóa, tính ngay trong DB (để đối chiếu với trigger khi checkout)
    public static long TongTienChuaXoa(SqliteConnection conn, long chiTietDatPhongId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT COALESCE(SUM(so_luong * don_gia), 0) FROM CHI_TIET_DICH_VU
                            WHERE chi_tiet_dat_phong_id = $ct AND da_xoa = 0";
        cmd.Them("$ct", chiTietDatPhongId);
        return (long)cmd.ExecuteScalar()!;
    }

    // CO-01: lưu một dòng; trigger trg_ctdv_insert_guard kiểm tra lại DANG_O, dang_ban, tai_khoan
    public static long Them(SqliteConnection conn, long chiTietDatPhongId, DongDichVuDaGoi d)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"INSERT INTO CHI_TIET_DICH_VU
            (chi_tiet_dat_phong_id, dich_vu_id, ten_dich_vu_luc_goi, don_vi_luc_goi,
             so_luong, don_gia, thoi_diem, tai_khoan_id)
            VALUES ($ct, $dv, $ten, $dvi, $sl, $gia, $td, $tk);
            SELECT last_insert_rowid();";
        cmd.Them("$ct", chiTietDatPhongId);
        cmd.Them("$dv", d.DichVuId);
        cmd.Them("$ten", d.TenLucGoi);
        cmd.Them("$dvi", d.DonViLucGoi);
        cmd.Them("$sl", d.SoLuong);
        cmd.Them("$gia", d.DonGia);
        cmd.ThemGio("$td", d.ThoiDiem);
        cmd.Them("$tk", d.TaiKhoanId);
        return (long)cmd.ExecuteScalar()!;
    }

    // Lưu tất cả hoặc không lưu gì: nếu một dòng ném SqliteException thì caller rollback cả transaction
    public static List<long> ThemNhieu(SqliteConnection conn, long chiTietDatPhongId, IEnumerable<DongDichVuDaGoi> cacDong)
    {
        var ids = new List<long>();
        foreach (var d in cacDong) ids.Add(Them(conn, chiTietDatPhongId, d));
        return ids;
    }

    // CO-02: xóa mềm. Trả false nếu dòng không tồn tại / đã xóa trước đó (idempotent, không xóa lần hai)
    public static bool XoaMem(SqliteConnection conn, long id, string ghiChuDaChuanHoa, long taiKhoanXoaId, DateTime thoiDiem)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"UPDATE CHI_TIET_DICH_VU
            SET da_xoa = 1, ghi_chu_xoa = $gc, tai_khoan_xoa_id = $tk, thoi_diem_xoa = $td
            WHERE id = $id AND da_xoa = 0";
        cmd.Them("$gc", ghiChuDaChuanHoa);
        cmd.Them("$tk", taiKhoanXoaId);
        cmd.ThemGio("$td", thoiDiem);
        cmd.Them("$id", id);
        return cmd.ExecuteNonQuery() == 1;
    }

    internal static ChiTietDichVu DocMotDong(SqliteDataReader r) => new ChiTietDichVu
    {
        Id = r.Long("id"),
        ChiTietDatPhongId = r.Long("chi_tiet_dat_phong_id"),
        DichVuId = r.Long("dich_vu_id"),
        TenDichVuLucGoi = r.Chuoi("ten_dich_vu_luc_goi"),
        DonViLucGoi = r.ChuoiNull("don_vi_luc_goi"),
        SoLuong = r.Int("so_luong"),
        DonGia = r.Long("don_gia"),
        ThoiDiem = r.ThoiGian("thoi_diem"),
        TaiKhoanId = r.LongNull("tai_khoan_id"),
        DaXoa = r.Bool("da_xoa"),
        GhiChuXoa = r.ChuoiNull("ghi_chu_xoa"),
        TaiKhoanXoaId = r.LongNull("tai_khoan_xoa_id"),
        ThoiDiemXoa = r.ThoiGianNull("thoi_diem_xoa")
    };
}