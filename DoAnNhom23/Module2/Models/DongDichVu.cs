namespace DoAnNhom23.Module2.Models;

public class DongDichVu
{
    public string TenDichVu { get; set; } = string.Empty;
    public int SoLuong { get; set; }
    public long DonGia { get; set; }
    // xóa mềm: dòng đã xóa không được tính tiền
    public bool DaXoa { get; set; }

    public DongDichVu() { }

    public DongDichVu(string tenDichVu, int soLuong, long donGia, bool daXoa = false)
    {
        TenDichVu = tenDichVu;
        SoLuong = soLuong;
        DonGia = donGia;
        DaXoa = daXoa;
    }

    public long ThanhTien => checked((long)SoLuong * DonGia);
}