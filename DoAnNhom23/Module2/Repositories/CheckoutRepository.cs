using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module2.Results;

namespace DoAnNhom23.Module2.Repositories;

// Dữ liệu một dòng phòng cần cho CO-01/02/03 (repo Module 1 chưa đọc tien_phong/tien_dich_vu)
public record DongPhongCheckout(
    long Id,
    long DatPhongId,
    long? PhongId,
    long GiaMoiDem,
    long GiaMoiGio,
    DateTime? CheckinThucTe,
    DateTime? CheckoutThucTe,
    DateTime? HuyLuc,
    long? TienPhong,
    long? TienDichVu)
{
    // Trạng thái suy ra, cùng quy tắc với Module 1 (mục 5.2 đặc tả tổng thể)
    public TrangThaiDongPhong TrangThai =>
        HuyLuc != null ? TrangThaiDongPhong.NO_SHOW
        : CheckinThucTe == null ? TrangThaiDongPhong.CHUA_NHAN
        : CheckoutThucTe == null ? TrangThaiDongPhong.DANG_O
        : TrangThaiDongPhong.DA_TRA;
}

public static class CheckoutRepository
{
    private const string CacCot =
        @"id, dat_phong_id, phong_id, gia_moi_dem, gia_moi_gio, checkin_thuc_te, checkout_thuc_te,
          huy_luc, tien_phong, tien_dich_vu";

    public static DongPhongCheckout? TimTheoId(SqliteConnection conn, long chiTietDatPhongId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT {CacCot} FROM CHI_TIET_DAT_PHONG WHERE id = $id";
        cmd.Them("$id", chiTietDatPhongId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? DocMotDong(r) : null;
    }

    // Các dòng DANG_O (để chọn phòng khi gọi dịch vụ / trả phòng)
    public static List<DongPhongCheckout> LayDongDangO(SqliteConnection conn, long? datPhongId = null)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $@"SELECT {CacCot} FROM CHI_TIET_DAT_PHONG
            WHERE checkin_thuc_te IS NOT NULL AND checkout_thuc_te IS NULL AND huy_luc IS NULL
              {(datPhongId == null ? "" : "AND dat_phong_id = $dp")}
            ORDER BY id";
        if (datPhongId != null) cmd.Them("$dp", datPhongId);
        using var r = cmd.ExecuteReader();
        var ds = new List<DongPhongCheckout>();
        while (r.Read()) ds.Add(DocMotDong(r));
        return ds;
    }

    // CO-03 bước 5: chốt checkout_thuc_te + tien_phong + tien_dich_vu đúng một lần.
    // Điều kiện WHERE kiểm tra lại DANG_O trong transaction; trả false nếu dòng đã bị thao tác khác trả trước.
    // Trigger trg_ctdp_after_checkout_start_cleaning đã tự đặt PHONG.can_don_dep=1 và don_xong_luc
    // (checkout + thoi_gian_don_phut) trong cùng statement này, nên không cần UPDATE PHONG thêm.
    public static bool GhiCheckout(SqliteConnection conn, long chiTietDatPhongId, KetQuaTraPhong kq)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"UPDATE CHI_TIET_DAT_PHONG
            SET checkout_thuc_te = $co, tien_phong = $tp, tien_dich_vu = $dv
            WHERE id = $id
              AND checkin_thuc_te IS NOT NULL AND checkout_thuc_te IS NULL AND huy_luc IS NULL";
        cmd.ThemGio("$co", kq.CheckoutThucTe);
        cmd.Them("$tp", kq.TienPhong.TienPhong);
        cmd.Them("$dv", kq.TienDichVu);
        cmd.Them("$id", chiTietDatPhongId);
        return cmd.ExecuteNonQuery() == 1;
    }

    internal static DongPhongCheckout DocMotDong(SqliteDataReader r) => new DongPhongCheckout(
        Id: r.Long("id"),
        DatPhongId: r.Long("dat_phong_id"),
        PhongId: r.LongNull("phong_id"),
        GiaMoiDem: r.Long("gia_moi_dem"),
        GiaMoiGio: r.Long("gia_moi_gio"),
        CheckinThucTe: r.ThoiGianNull("checkin_thuc_te"),
        CheckoutThucTe: r.ThoiGianNull("checkout_thuc_te"),
        HuyLuc: r.ThoiGianNull("huy_luc"),
        TienPhong: r.LongNull("tien_phong"),
        TienDichVu: r.LongNull("tien_dich_vu"));
}