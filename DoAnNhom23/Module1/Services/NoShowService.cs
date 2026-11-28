using Microsoft.Data.Sqlite;

using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Repositories;
using DoAnNhom23.Module1.Results;
namespace DoAnNhom23.Module1.Services;

public static class NoShowService
{
    // Khách báo đến muộn: đặt lại mốc no-show
    public static KetQuaThaoTac BaoDenMuon(SqliteConnection conn, long datPhongId, DateTime gioMoi, DateTime now)
    {
        now = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);
        gioMoi = new DateTime(gioMoi.Year, gioMoi.Month, gioMoi.Day, gioMoi.Hour, gioMoi.Minute, gioMoi.Second);

        using var tx = conn.BeginTransaction();
        try
        {
            var dp = DatPhongRepository.LayTatCa(conn).FirstOrDefault(d => d.Id == datPhongId);
            if (dp == null) return KetQuaThaoTac.Loi("Không tìm thấy đặt phòng.");
            if (dp.TrangThai != TrangThaiDatPhong.DA_DAT && dp.TrangThai != TrangThaiDatPhong.DANG_O)
                return KetQuaThaoTac.Loi("Chỉ báo đến muộn cho đặt phòng đã cọc hoặc đang ở.");

            var chiTiets = ChiTietDatPhongRepository.LayTatCa(conn);
            if (!chiTiets.Any(c => c.DatPhongId == dp.Id && c.TrangThai() == TrangThaiDongPhong.CHUA_NHAN))
                return KetQuaThaoTac.Loi("Đặt phòng không còn dòng phòng nào chưa đến.");

            if (gioMoi <= now) return KetQuaThaoTac.Loi("Giờ đến mới phải sau thời điểm hiện tại.");
            if (gioMoi <= dp.NgayDen) return KetQuaThaoTac.Loi("Giờ đến mới phải sau ngày đến đã đặt.");
            if (gioMoi > dp.NgayDi) return KetQuaThaoTac.Loi("Giờ đến mới không được sau ngày đi.");

            DatPhongRepository.DatGioGiuPhong(conn, dp.Id, gioMoi);
            tx.Commit();
            return new KetQuaThaoTac { ThanhCong = true, DatPhongId = dp.Id, MaDatPhong = dp.MaDatPhong,
                                       ThongBao = $"Đã giữ phòng đến {gioMoi:dd/MM/yyyy HH:mm}." };
        }
        catch (SqliteException e) { return KetQuaThaoTac.Loi("Không lưu được: " + e.Message); }
    }

    // đã đặt: bỏ chiTietId (null). đang ở : bắt buộc chiTietId của dòng chưa đến.
    public static KetQuaThaoTac XacNhanKhongDen(SqliteConnection conn, long datPhongId,
                                                long? chiTietId, DateTime now)
    {
        now = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);

        using var tx = conn.BeginTransaction();
        try
        {
            var dp = DatPhongRepository.LayTatCa(conn).FirstOrDefault(d => d.Id == datPhongId);
            if (dp == null) return KetQuaThaoTac.Loi("Không tìm thấy đặt phòng.");

            var moc = dp.LayMocNoShow();
            if (now < moc)
                return KetQuaThaoTac.Loi($"Chưa đến mốc no-show ({moc:dd/MM/yyyy HH:mm:ss}).");

            var chiTiets = ChiTietDatPhongRepository.LayTatCa(conn).Where(c => c.DatPhongId == dp.Id).OrderBy(c => c.Id).ToList();

            if (dp.TrangThai == TrangThaiDatPhong.DA_DAT)
            {
                ChiTietDatPhongRepository.BoGanPhongTheoDatPhong(conn, dp.Id);
                if (DatPhongRepository.HuyNoShow(conn, dp.Id, now) == 0)
                    return KetQuaThaoTac.Loi("Không xử lý được no-show.");
                tx.Commit();
                return new KetQuaThaoTac { ThanhCong = true, DatPhongId = dp.Id, MaDatPhong = dp.MaDatPhong,
                    ThongBao = $"Đã hủy do không đến. Giữ lại toàn bộ cọc {dp.TienCoc:N0} đ." };
            }

            if (dp.TrangThai != TrangThaiDatPhong.DANG_O)
                return KetQuaThaoTac.Loi("Chỉ xử lý no-show cho đặt phòng đã cọc hoặc đang ở.");
            if (chiTietId == null) return KetQuaThaoTac.Loi("Chọn dòng phòng không đến.");

            var dong = chiTiets.FirstOrDefault(c => c.Id == chiTietId);
            if (dong == null || dong.TrangThai() != TrangThaiDongPhong.CHUA_NHAN)
                return KetQuaThaoTac.Loi("Chỉ xử lý được dòng phòng chưa check-in và chưa bị hủy.");

            
            long tongGia = chiTiets.Sum(c => c.GiaMoiDem);
            long coc = 0;
            if (dp.TienCoc > 0 && tongGia > 0)
            {
                if (dong.Id == chiTiets.Last().Id)
                    coc = dp.TienCoc - chiTiets.Where(c => c.Id != dong.Id)
                                               .Sum(c => dp.TienCoc * c.GiaMoiDem / tongGia);
                else
                    coc = dp.TienCoc * dong.GiaMoiDem / tongGia;
            }

            if (ChiTietDatPhongRepository.GhiNoShow(conn, dong.Id, now, coc) == 0)
                return KetQuaThaoTac.Loi("Không xử lý được no-show.");
            tx.Commit();
            return new KetQuaThaoTac { ThanhCong = true, DatPhongId = dp.Id, MaDatPhong = dp.MaDatPhong,
                ThongBao = $"Đã hủy dòng phòng không đến. Giữ lại {coc:N0} đ tiền cọc." };
        }
        catch (SqliteException e) { return KetQuaThaoTac.Loi("Không lưu được: " + e.Message); }
    }
}