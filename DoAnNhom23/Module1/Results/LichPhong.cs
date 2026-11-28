using DoAnNhom23.Module1.Enums;
namespace DoAnNhom23.Module1.Results;

public class MucLich
{
    public DateTime Tu { get; set; }
    public DateTime? Den { get; set; }        // null = đến khi trả phòng
    public string LoaiMuc { get; set; } = ""; // "Đang ở" / "Đang dọn" / "Đã đặt"
    public string? MaDatPhong { get; set; }   // null khi người xem là khách
}

public class LichPhong
{
    public string SoPhong { get; set; } = "";
    public int Tang { get; set; }
    public long LoaiPhongId { get; set; }
    public CheDoPhong CheDo { get; set; }
    public MauPhong Mau { get; set; }
    public List<MucLich> CacKhoang { get; set; } = new();
    public DateTime? DuKienGiao { get; set; }
    public string GhiChuDuKien { get; set; } = "";
}