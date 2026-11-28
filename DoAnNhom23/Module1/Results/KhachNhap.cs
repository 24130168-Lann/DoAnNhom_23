

using DoAnNhom23.Module1.Enums;

namespace DoAnNhom23.Module1.Results;

public class KhachNhap
{
    public string HoTen { get; set; } = "";
    public string? SoDienThoai { get; set; }
    public LoaiGiayTo? LoaiGiayTo { get; set; }
    public string? SoGiayTo { get; set; }
}