using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module2.Models;
using DoAnNhom23.Module2.Results;

namespace DoAnNhom23.Module2.Repositories;

// Phần của DAT_PHONG mà Module 2 được đọc/ghi: dữ liệu cho CO-04 và metadata lệnh hoàn cọc dư (HD-07).
// Module 2 KHÔNG ghi huy_luc/coc_giu_lai/trạng thái (trừ DA_TRA qua trigger khi INSERT HOA_DON).
public static class DatPhongHoaDonRepository
{
    // Đọc đủ dữ liệu để LapHoaDonService.Lap quyết định và tính hóa đơn
    public static DatPhongTinhHoaDon? LayDeTinhHoaDon(SqliteConnection conn, long datPhongId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT d.ma_dat_phong, k.ho_ten, d.trang_thai, d.la_vang_lai, d.tien_coc,
                   d.tk_hoan_ten, d.tk_hoan_so, d.tk_hoan_ngan_hang,
                   EXISTS (SELECT 1 FROM HOA_DON h WHERE h.dat_phong_id = d.id) AS da_co_hoa_don
            FROM DAT_PHONG d JOIN KHACH_HANG k ON k.id = d.khach_hang_id
            WHERE d.id = $id";
        cmd.Them("$id", datPhongId);

        string ma, ten; TrangThaiDatPhong tt; bool vangLai; long coc; bool daCo;
        string? tkTen, tkSo, tkBank;
        using (var r = cmd.ExecuteReader())
        {
            if (!r.Read()) return null;
            ma = r.Chuoi("ma_dat_phong");
            ten = r.Chuoi("ho_ten");
            tt = r.Enum<TrangThaiDatPhong>("trang_thai");
            vangLai = r.Bool("la_vang_lai");
            coc = r.Long("tien_coc");
            tkTen = r.ChuoiNull("tk_hoan_ten");
            tkSo = r.ChuoiNull("tk_hoan_so");
            tkBank = r.ChuoiNull("tk_hoan_ngan_hang");
            daCo = r.Bool("da_co_hoa_don");
        }

        return new DatPhongTinhHoaDon(ma, ten, tt, vangLai, coc, daCo,
            LayCacDong(conn, datPhongId), tkTen, tkSo, tkBank);
    }

    public static long? TimIdTheoMa(SqliteConnection conn, string maDatPhong)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id FROM DAT_PHONG WHERE ma_dat_phong = $ma";
        cmd.Them("$ma", maDatPhong);
        var kq = cmd.ExecuteScalar();
        return kq is null or DBNull ? null : (long)kq;
    }

    private static List<DongPhongTinhHoaDon> LayCacDong(SqliteConnection conn, long datPhongId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT id, checkin_thuc_te, checkout_thuc_te, huy_luc, coc_giu_lai, tien_phong, tien_dich_vu
                            FROM CHI_TIET_DAT_PHONG WHERE dat_phong_id = $dp ORDER BY id";
        cmd.Them("$dp", datPhongId);
        using var r = cmd.ExecuteReader();
        var ds = new List<DongPhongTinhHoaDon>();
        while (r.Read())
            ds.Add(new DongPhongTinhHoaDon(
                Id: r.Int("id"),
                CheckinThucTe: r.ThoiGianNull("checkin_thuc_te"),
                CheckoutThucTe: r.ThoiGianNull("checkout_thuc_te"),
                HuyLuc: r.ThoiGianNull("huy_luc"),
                CocGiuLai: r.Long("coc_giu_lai"),
                TienPhong: r.LongNull("tien_phong"),
                TienDichVu: r.LongNull("tien_dich_vu")));
        return ds;
    }

    // HD-07 / GAP-06: ghi lệnh hoàn duy nhất lên DAT_PHONG, PHẢI gọi trước HoaDonRepository.Them, cùng transaction.
    // WHERE ma_hoan_coc IS NULL => chỉ ghi được đúng một lần.
    // Trả true nếu vừa ghi mới; false nếu đã có lệnh hoàn (retry) – caller kiểm tra thêm bằng LayMaHoanCoc nếu cần.
    public static bool GhiLenhHoan(SqliteConnection conn, long datPhongId, LenhHoanCoc lenh)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"UPDATE DAT_PHONG
            SET tien_coc_hoan = $tien, ma_hoan_coc = $ma, thoi_diem_hoan_coc = $td, noi_dung_hoan_coc = $nd
            WHERE id = $id AND ma_hoan_coc IS NULL";
        cmd.Them("$tien", lenh.SoTien);
        cmd.Them("$ma", lenh.MaHoanCoc);
        cmd.ThemGio("$td", lenh.ThoiDiem);
        cmd.Them("$nd", lenh.NoiDung);
        cmd.Them("$id", datPhongId);
        return cmd.ExecuteNonQuery() == 1;
    }

    public static string? LayMaHoanCoc(SqliteConnection conn, long datPhongId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT ma_hoan_coc FROM DAT_PHONG WHERE id = $id";
        cmd.Them("$id", datPhongId);
        var kq = cmd.ExecuteScalar();
        return kq is null or DBNull ? null : (string)kq;
    }
}