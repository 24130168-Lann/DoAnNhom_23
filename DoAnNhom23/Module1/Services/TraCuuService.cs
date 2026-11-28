using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Models;
using DoAnNhom23.Module1.Repositories;
using DoAnNhom23.Module1.Results;
namespace DoAnNhom23.Module1.Services;

public static class TraCuuService
{
    // AC-01: khách tự thao tác phải nhập đúng cả 4 thông tin
    public static DatPhong? XacThucKhach(SqliteConnection conn, string hoTen, string soGiayTo,
                                         string maDatPhong, string soDienThoai)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT d.*, k.ho_ten AS ten_nguoi_dat
            FROM DAT_PHONG d JOIN KHACH_HANG k ON k.id = d.khach_hang_id
            WHERE d.ma_dat_phong = $ma AND k.so_dien_thoai = $sdt AND k.so_giay_to = $so";
        cmd.Them("$ma", maDatPhong.Trim());
        cmd.Them("$sdt", soDienThoai.Trim());
        cmd.Them("$so", soGiayTo.Trim());
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;

        // So tên trong C# vì hàm lower() của SQLite không xử lý chữ tiếng Việt có dấu
        var tenDB = string.Join(' ', r.Chuoi("ten_nguoi_dat").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var tenNhap = string.Join(' ', hoTen.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (!string.Equals(tenDB, tenNhap, StringComparison.OrdinalIgnoreCase)) return null;

        return DatPhongRepository.DocMotDong(r);
    }

    // DP-10: Nhân viên / Chủ tìm theo nhiều tiêu chí
    public static List<KetQuaTraCuu> TimKiem(SqliteConnection conn, TieuChiTraCuu tc, DateTime now)
    {
        DongBoService.XuLyHetHanCoc(conn, now);       // CP-14: đồng bộ hết hạn trước khi tra cứu

        using var cmd = conn.CreateCommand();
        var dk = new List<string>();
        if (!string.IsNullOrWhiteSpace(tc.MaDatPhong))
        { dk.Add("d.ma_dat_phong LIKE $ma"); cmd.Them("$ma", "%" + tc.MaDatPhong.Trim() + "%"); }
        if (!string.IsNullOrWhiteSpace(tc.TenNguoiDat))
        { dk.Add("k.ho_ten LIKE $ten"); cmd.Them("$ten", "%" + tc.TenNguoiDat.Trim() + "%"); }
        if (!string.IsNullOrWhiteSpace(tc.SoDienThoai))
        { dk.Add("k.so_dien_thoai LIKE $sdt"); cmd.Them("$sdt", "%" + tc.SoDienThoai.Trim() + "%"); }
        if (!string.IsNullOrWhiteSpace(tc.SoGiayTo))
        { dk.Add("k.so_giay_to LIKE $so"); cmd.Them("$so", "%" + tc.SoGiayTo.Trim() + "%"); }
        if (tc.KhoangNgayDen != null)
        {
            dk.Add("datetime(d.ngay_den) >= datetime($tu) AND datetime(d.ngay_den) < datetime($den)");
            cmd.ThemGio("$tu", tc.KhoangNgayDen.Tu);
            cmd.ThemGio("$den", tc.KhoangNgayDen.Den);
        }
        if (tc.TrangThai != null)
        { dk.Add("d.trang_thai = $tt"); cmd.Them("$tt", tc.TrangThai.Value.ToString()); }

        cmd.CommandText = @"SELECT d.*, k.ho_ten AS ten_nguoi_dat,
              (SELECT COUNT(*) FROM CHI_TIET_DAT_PHONG c WHERE c.dat_phong_id = d.id) AS so_dong,
              (SELECT COUNT(*) FROM CHI_TIET_DAT_PHONG c WHERE c.dat_phong_id = d.id
                 AND c.checkin_thuc_te IS NOT NULL AND c.checkout_thuc_te IS NULL AND c.huy_luc IS NULL) AS so_dong_dang_o
            FROM DAT_PHONG d JOIN KHACH_HANG k ON k.id = d.khach_hang_id "
            + (dk.Count > 0 ? "WHERE " + string.Join(" AND ", dk) : "")
            + " ORDER BY d.id DESC";

        var kq = new List<KetQuaTraCuu>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var dp = DatPhongRepository.DocMotDong(r);
            kq.Add(new KetQuaTraCuu
            {
                DatPhong = dp,
                TenNguoiDat = r.Chuoi("ten_nguoi_dat"),
                SoDongPhong = r.Int("so_dong"),
                HetHanCocCanDongBo = dp.TrangThai == TrangThaiDatPhong.CHO_COC
                                     && dp.HanThanhToanCoc != null && now >= dp.HanThanhToanCoc,
                QuaMocNoShow = dp.TrangThai == TrangThaiDatPhong.DA_DAT && now >= dp.LayMocNoShow(),
                DangOQuaGioTra = r.Int("so_dong_dang_o") > 0 && now > dp.NgayDi
            });
        }
        return kq;
    }
}