using DoAnNhom23.Module2.Services;

namespace DoAnNhom23.Module2.Results;

public record DongDichVuDaGoi(long DichVuId, string TenLucGoi, string? DonViLucGoi, int SoLuong, long DonGia,
    DateTime ThoiDiem, long TaiKhoanId)
{
    public long ThanhTien => TinhTienDichVuService.TinhThanhTien(SoLuong, DonGia);
}