using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Models;
using DoAnNhom23.Module1.Repositories;
using DoAnNhom23.Module1.Results;
namespace DoAnNhom23.Module1.Services;
public static class CheckInService
{
    // DP-06: phòng có thể check-in ngay cho một dòng phòng (phòng đã gán trước được xếp đầu)
    public static List<Phong> LietKePhongCheckIn(
        ChiTietDatPhong dong, DatPhong dp, DateTime now,
        List<Phong> phongs, List<DatPhong> datPhongs, List<ChiTietDatPhong> chiTiets, int thoiGianDon)
    {
        var datTheoId = datPhongs.ToDictionary(d => d.Id);
        var khoang = new KhoangThoiGian(now, dp.NgayDi.AddMinutes(thoiGianDon));
        return phongs
            .Where(p => p.LoaiPhongId == dong.LoaiPhongId && p.CheDo == CheDoPhong.THEO_NGAY
                        && KiemTraConPhongService.PhongTrongThucTe(p, chiTiets, now)
                        && !chiTiets.Any(c => c.Id != dong.Id && c.PhongId == p.Id
                            && KiemTraConPhongService.KhoangChiem(c, datTheoId[c.DatPhongId], thoiGianDon) is { } k
                            && k.Giao(khoang)))
            .OrderByDescending(p => p.Id == dong.PhongId)
            .ThenBy(p => p.Tang).ThenBy(p => p.SoPhong)
            .ToList();
    }

    // DP-05: phòng có thể gán trước (theo khoảng [ngày đến, ngày đi + dọn) của đặt phòng)
    public static List<Phong> LietKePhongGanDuoc(
        ChiTietDatPhong dong, DatPhong dp,
        List<Phong> phongs, List<DatPhong> datPhongs, List<ChiTietDatPhong> chiTiets, int thoiGianDon)
    {
        var datTheoId = datPhongs.ToDictionary(d => d.Id);
        var khoang = new KhoangThoiGian(dp.NgayDen, dp.NgayDi.AddMinutes(thoiGianDon));
        return phongs
            .Where(p => p.LoaiPhongId == dong.LoaiPhongId && p.CheDo == CheDoPhong.THEO_NGAY
                        && !chiTiets.Any(c => c.Id != dong.Id && c.PhongId == p.Id
                            && KhoangDuKien(c, datTheoId[c.DatPhongId], thoiGianDon) is { } k
                            && k.Giao(khoang)))
            .OrderBy(p => p.Tang).ThenBy(p => p.SoPhong)
            .ToList();
    }

    // Khi gán trước, khách đang ở được tính đến giờ trả dự kiến + dọn (gán tạm; check-in sẽ kiểm tra lại thực tế)
    private static KhoangThoiGian? KhoangDuKien(ChiTietDatPhong c, DatPhong d, int don)
    {
        if (c.TrangThai() != TrangThaiDongPhong.DANG_O)
            return KiemTraConPhongService.KhoangChiem(c, d, don);
        var tu = c.CheckinThucTe!.Value;
        var den = d.NgayDi.AddMinutes(don);
        return new KhoangThoiGian(tu, den > tu ? den : tu.AddMinutes(1));
    }

    // datPhongDaXacThucId: khách tự thao tác thì truyền id đặt phòng đã xác thực (AC-01); Nhân viên thì null
    public static KetQuaThaoTac CheckIn(SqliteConnection conn, long chiTietId, long phongId,
                                        List<KhachNhap> khachO, DateTime now, long? datPhongDaXacThucId = null)
    {
        now = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);

        if (khachO.Count == 0) return KetQuaThaoTac.Loi("Phải nhập ít nhất một khách ở phòng.");
        foreach (var k in khachO)
        {
            var loi = KiemTraDuLieu.HoTen(k.HoTen) ?? KiemTraDuLieu.GiayTo(k.LoaiGiayTo, k.SoGiayTo, batBuoc: false);
            if (loi != null) return KetQuaThaoTac.Loi(loi);
        }

        using var tx = conn.BeginTransaction();
        try
        {
            DongBoService.XuLyHetHanCoc(conn, now);
            DongBoService.DongBoDonDep(conn, now);

            var phongs = PhongRepository.LayTatCa(conn);
            var datPhongs = DatPhongRepository.LayTatCa(conn);
            var chiTiets = ChiTietDatPhongRepository.LayTatCa(conn);
            int don = CauHinhRepository.ThoiGianDonPhut(conn);

            var dong = chiTiets.FirstOrDefault(c => c.Id == chiTietId);
            if (dong == null) return KetQuaThaoTac.Loi("Không tìm thấy dòng phòng.");
            var dp = datPhongs.First(d => d.Id == dong.DatPhongId);

            if (datPhongDaXacThucId != null && datPhongDaXacThucId != dp.Id)
                return KetQuaThaoTac.Loi("Bạn không có quyền thao tác trên đặt phòng này.");
            if (dp.TrangThai != TrangThaiDatPhong.DA_DAT && dp.TrangThai != TrangThaiDatPhong.DANG_O)
                return KetQuaThaoTac.Loi("Đặt phòng chưa thanh toán cọc hoặc đã bị hủy nên không check-in được.");
            if (dong.TrangThai() != TrangThaiDongPhong.CHUA_NHAN)
                return KetQuaThaoTac.Loi("Dòng phòng này đã check-in, đã trả hoặc đã bị hủy.");
            if (now.Date < dp.NgayDen.Date)
                return KetQuaThaoTac.Loi($"Chưa đến ngày nhận phòng ({dp.NgayDen:dd/MM/yyyy}).");
            if (now >= dp.NgayDi)
                return KetQuaThaoTac.Loi("Đã quá thời điểm đi dự kiến, không thể check-in.");

            var hopLe = LietKePhongCheckIn(dong, dp, now, phongs, datPhongs, chiTiets, don);
            if (!hopLe.Any(p => p.Id == phongId))
                return KetQuaThaoTac.Loi("Phòng này chưa sẵn sàng (đang có khách, đang dọn hoặc đã có người đặt). Vui lòng chọn phòng khác cùng loại.");

            if (ChiTietDatPhongRepository.GhiCheckIn(conn, chiTietId, phongId, now) == 0)
                return KetQuaThaoTac.Loi("Không check-in được: dòng phòng không còn hợp lệ.");

            // trigger tự chuyển đặt phòng sang DANG_O khi dòng đầu tiên check-in - chỗ này chưa hiểu lắm, chắc phải xem lại 
            foreach (var khachId in khachO.Select(k => KhachVangLaiService.TimHoacTaoKhach(conn, k)).Distinct())
                KhachOPhongRepository.Them(conn, chiTietId, khachId);

            tx.Commit();
            return new KetQuaThaoTac { ThanhCong = true, DatPhongId = dp.Id, MaDatPhong = dp.MaDatPhong,
                                       ThongBao = "Check-in thành công." };
        }
        catch (SqliteException e)
        {
            return KetQuaThaoTac.Loi("Không lưu được: " + e.Message);
        }
    }

    // DP-05: gán phòng cho dòng chưa nhận; phongId = null để bỏ gán
    public static KetQuaThaoTac Gan(SqliteConnection conn, long chiTietId, long? phongId)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            var phongs = PhongRepository.LayTatCa(conn);
            var datPhongs = DatPhongRepository.LayTatCa(conn);
            var chiTiets = ChiTietDatPhongRepository.LayTatCa(conn);
            int don = CauHinhRepository.ThoiGianDonPhut(conn);

            var dong = chiTiets.FirstOrDefault(c => c.Id == chiTietId);
            if (dong == null) return KetQuaThaoTac.Loi("Không tìm thấy dòng phòng.");
            var dp = datPhongs.First(d => d.Id == dong.DatPhongId);

            if (dp.TrangThai != TrangThaiDatPhong.DA_DAT && dp.TrangThai != TrangThaiDatPhong.DANG_O)
                return KetQuaThaoTac.Loi("Chỉ gán phòng cho đặt phòng đã cọc hoặc đang ở.");
            if (dong.TrangThai() != TrangThaiDongPhong.CHUA_NHAN)
                return KetQuaThaoTac.Loi("Dòng đã check-in, đã trả hoặc đã hủy thì không gán/bỏ gán được.");

            if (phongId != null)
            {
                var ganDuoc = LietKePhongGanDuoc(dong, dp, phongs, datPhongs, chiTiets, don);
                if (!ganDuoc.Any(p => p.Id == phongId))
                    return KetQuaThaoTac.Loi("Không gán được: phòng khác loại hoặc đã có đặt phòng khác trong khoảng thời gian này.");
            }

            ChiTietDatPhongRepository.GanPhong(conn, chiTietId, phongId);
            tx.Commit();
            return new KetQuaThaoTac { ThanhCong = true, ThongBao = phongId == null ? "Đã bỏ gán phòng." : "Đã gán phòng." };
        }
        catch (SqliteException e)
        {
            return KetQuaThaoTac.Loi("Không lưu được: " + e.Message);
        }
    }
}