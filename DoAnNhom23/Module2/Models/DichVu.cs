namespace DoAnNhom23.Module2.Models;

public class DichVu
{
    public long Id { get; set; }
    public string Ten { get; set; } = string.Empty;
    public long DonGia { get; set; }
    public string? DonVi { get; set; }
    public bool DangBan { get; set; }
}