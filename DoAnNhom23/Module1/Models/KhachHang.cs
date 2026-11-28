using System.Text.RegularExpressions;
using DoAnNhom23.Module1.Enums;

namespace DoAnNhom23.Module1.Models;

public class KhachHang
{
    public long Id { get; set; }
    public string HoTen { get; set; } = "";
    public string? SoDienThoai { get; set; }
    public LoaiGiayTo? LoaiGiayTo { get; set; }
    public string? SoGiayTo { get; set; }

   
}