



using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Results;
using Microsoft.Data.Sqlite;

namespace DoAnNhom23.Module1.Services;

public class HuyDatPhongService
{
    public static long TinhTienHoan(long tienCoc, DateTime ngayDen, DateTime now, LyDoHuy ly, bool daCoc)
    {
        if (!daCoc) return 0;
        if (ly == LyDoHuy.KHACH_SAN_HUY || ly == LyDoHuy.BAT_KHA_KHANG) return tienCoc;
        double gio = (ngayDen - now).TotalHours;
        if (gio >= 48) return tienCoc;
        if (gio >= 24) return tienCoc * 50 / 100;
        return 0;
    } 
    public static KetQuaThaoTac Huy(SqliteConnection conn, long datPhongId, LyDoHuy ly, string? ghiChu, DateTime now,
        long? datPhongDaXacThucId = null)
    {
        now = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);
        ghiChu = string.IsNullOrWhiteSpace(ghiChu) ? null : ghiChu.Trim();
        if (ly != LyDoHuy.KHACH_HUY && ly != LyDoHuy.KHACH_SAN_HUY && ly != LyDoHuy.BAT_KHA_KHANG)
            return KetQuaThaoTac.Loi("Lý do không có hợp lệ.");
        if (datPhongDaXacThucId != null)
        {
            if (datPhongDaXacThucId != datPhongId) return KetQuaThaoTac.Loi("Bạn không có quyền thao tác trên đặt phòng này.");
            if (ly != LyDoHuy.KHACH_HUY) return KetQuaThaoTac.Loi("Khách chỉ được hủy với lý do khách hủy.");
        }
        if (ghiChu != null && ghiChu.Length > 200) return KetQuaThaoTac.Loi("Ghi chú tối đa 200 ký tự.");
        if (ly != LyDoHuy.KHACH_HUY && ghiChu == null) return KetQuaThaoTac.Loi("Phải nhập ghi chú khi khách sạn hủy hoặc bất khả kháng.");
        using var tx = conn.BeginTransaction();
        try
        {
            DongBoService.XuLyHetHanCoc(conn, now);

            var dp = DatPhongRepository.LayTatCa(conn).FirstOrDefault(d => d.Id == datPhongId);
            if (dp == null) return KetQuaThaoTac.Loi("Không tìm thấy đặt phòng.");
            if (dp.TrangThai != TrangThaiDatPhong.CHO_COC && dp.TrangThai != TrangThaiDatPhong.DA_DAT)
                return KetQuaThaoTac.Loi("Chỉ hủy được đặt phòng đang chờ cọc hoặc đã cọc.");
            bool daCoc = dp.TrangThai == TrangThaiDatPhong.DA_DAT;
            if (!daCoc && ly != LyDoHuy.KHACH_HUY)
                return KetQuaThaoTac.Loi("Đặt phòng chưa cọc chỉ hủy được với lý do khách hủy.");
            long hoan = TinhTienHoan(dp.TienCoc, dp.NgayDen, now, ly, daCoc);
            if (DatPhongRepository.Huy(conn, dp.Id, ly, ghiChu, now, hoan) == 0)
                return KetQuaThaoTac.Loi("Không hủy được đặt phòng.");

            tx.Commit();
            return new KetQuaThaoTac { ThanhCong = true, DatPhongId = dp.Id, MaDatPhong = dp.MaDatPhong,
                ThongBao = hoan > 0 ? $"Đã hủy. Hoàn cọc {hoan:N0} đ." : "Đã hủy. Không hoàn cọc." };
        }
        catch (SqliteException e)
        {
           return KetQuaThaoTac.Loi("Không lưu được: " + e.Message);
        }
    }
}