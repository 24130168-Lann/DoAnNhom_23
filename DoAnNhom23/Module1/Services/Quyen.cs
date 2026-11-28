using DoAnNhom23.Module1.Enums;
namespace DoAnNhom23.Module1.Services;

public static class Quyen
{
    // Chủ dùng mọi lý do hủy. Nhân viên chỉ KHACH_HUY và KHACH_SAN_HUY (khi hết phòng thật, BR-12, UI kiểm tra).
    public static bool DuocDungLyDoHuy(VaiTro vaiTro, LyDoHuy ly) =>
        vaiTro == VaiTro.CHU || ly == LyDoHuy.KHACH_HUY || ly == LyDoHuy.KHACH_SAN_HUY;

    public static bool QuanLyTaiKhoan(VaiTro vaiTro) => vaiTro == VaiTro.CHU;
}