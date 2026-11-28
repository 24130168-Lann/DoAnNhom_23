using DoAnNhom23.Module1.Models;

namespace DoAnNhom23.Module1.Results;

public class KetQuaTraCuu
{
    public DatPhong DatPhong { get; set; } = new();
    public string TenNguoiDat { get; set; } = "";
    public int SoDongPhong { get; set; }
    public bool HetHanCocCanDongBo { get; set; }   // CHO_COC quá hạn
    public bool QuaMocNoShow { get; set; }         // DA_DAT quá mốc no-show
    public bool DangOQuaGioTra { get; set; }       // có dòng đang ở mà đã qua ngay_di (BR-11)
}