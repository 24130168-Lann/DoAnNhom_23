namespace DoAnNhom23.Module2.Models;

public class ChiTietDichVu
{
    public long Id { get; set; }
    public long ChiTietDatPhongId { get; set; }
    public long DichVuId { get; set; }
    public string TenDichVuLucGoi { get; set; } = string.Empty;
    public string? DonViLucGoi { get; set; }
    public int SoLuong { get; set; }          //số lượng trong khoảng 1-99, slg là 0 => gây ra lỗi
    public long DonGia { get; set; }
    public DateTime ThoiDiem { get; set; }
    public long? TaiKhoanId { get; set; }   

    // xóa mềm 
    public bool DaXoa { get; set; }
    public string? GhiChuXoa { get; set; }    // 1..200 ký tự khi DaXoa
    public long? TaiKhoanXoaId { get; set; }
    public DateTime? ThoiDiemXoa { get; set; }
}