using DoAnNhom23.Module2.Enums;

namespace DoAnNhom23.Module2.Models;

public class HoaDon
{
    public long Id { get; set; }
    public string MaHoaDon { get; set; } = string.Empty;
    public long DatPhongId { get; set; }
    public DateTime ThoiDiemLap { get; set; }
    public long TongTienPhong { get; set; }
    public long TongTienDichVu { get; set; }
    public long TienCocConLai { get; set; }
    public long SoTienConLai { get; set; }   
    public TrangThaiHoaDon TrangThai { get; set; }
    public DateTime? ThoiDiemThanhToan { get; set; }
}