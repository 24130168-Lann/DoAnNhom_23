using DoAnNhom23.Module2.Enums;
using DoAnNhom23.Module2.Results;

namespace DoAnNhom23.Module2.Services;

// hanh toán và danh sách hóa đơn chưa thanh toán
public static class ThanhToanHoaDonService
{
    // Hệ thống tự lấy so_tien_con_lai.chỉ ghi nhận 1 lần
    public static KetQuaThanhToan MoPhongThanhToan(KetQuaHoaDon hoaDon, DateTime thoiDiem)
    {
        ArgumentNullException.ThrowIfNull(hoaDon);

        if (hoaDon.TrangThai == TrangThaiHoaDon.DA_THANH_TOAN || hoaDon.SoTienConLai <= 0)
            return new KetQuaThanhToan(hoaDon, false);

        // điều kiện của hoá đơn thoi_diem_thanh_toan >= thoi_diem_lap
        if (thoiDiem < hoaDon.ThoiDiemLap)
            throw new ArgumentException("Thời điểm thanh toán không được trước thời điểm lập hóa đơn.", nameof(thoiDiem));

        return new KetQuaThanhToan(
            hoaDon with { TrangThai = TrangThaiHoaDon.DA_THANH_TOAN, ThoiDiemThanhToan = thoiDiem },
            true);
    }
    
    public static string? NoiDungQr(KetQuaHoaDon hoaDon)
    {
        ArgumentNullException.ThrowIfNull(hoaDon);
        return hoaDon.CanThanhToan ? $"{hoaDon.MaHoaDon}|{hoaDon.SoTienConLai}" : null;
    }

    // CHO_THANH_TOAN và so_tien_con_lai > 0
    public static IReadOnlyList<KetQuaHoaDon> HoaDonChuaThanhToan(IEnumerable<KetQuaHoaDon> cacHoaDon)
    {
        ArgumentNullException.ThrowIfNull(cacHoaDon);
        return cacHoaDon
            .Where(h => h.TrangThai == TrangThaiHoaDon.CHO_THANH_TOAN && h.SoTienConLai > 0)
            .OrderByDescending(h => h.ThoiDiemLap)
            .ToList();
    }
}