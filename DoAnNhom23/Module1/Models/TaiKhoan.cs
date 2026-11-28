
using DoAnNhom23.Module1.Enums;
namespace DoAnNhom23.Module1.Models;

public class TaiKhoan
{
    public long Id { get; set; }
    public string TenDangNhap { get; set; } = "";
    public string MatKhauBam { get; set; } = "";
    public VaiTro VaiTro { get; set; }
    public bool DangHoatDong { get; set; }
}