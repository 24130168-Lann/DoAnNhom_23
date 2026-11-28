using Microsoft.Data.Sqlite;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Models;
using DoAnNhom23.Module1.Repositories;
using DoAnNhom23.Module1.Results;
namespace DoAnNhom23.Module1.Services;

public static class TaiKhoanService
{
    // AC-05: tài khoản Chủ được tạo sẵn. Gọi một lần khi khởi động ứng dụng.
    public static void DamBaoCoTaiKhoanChu(SqliteConnection conn)
    {
        if (TaiKhoanRepository.CoTaiKhoanChu(conn)) return;
        TaiKhoanRepository.Them(conn, "chu", MatKhau.Bam("Chu@123"), VaiTro.CHU);
    }

    // AC-03, AC-06: sai tên hoặc sai mật khẩu đều báo chung một câu; tài khoản khóa không đăng nhập được
    public static TaiKhoan? DangNhap(SqliteConnection conn, string ten, string matKhau, out string loi)
    {
        loi = "";
        ten = (ten ?? "").Trim();
        if (ten.Length == 0 || string.IsNullOrEmpty(matKhau))
        {
            loi = "Nhập tên đăng nhập và mật khẩu.";
            return null;
        }
        var tk = TaiKhoanRepository.TimTheoTen(conn, ten);
        if (tk == null || !MatKhau.KiemTra(matKhau, tk.MatKhauBam))
        {
            loi = "Sai tên đăng nhập hoặc mật khẩu.";
            return null;
        }
        if (!tk.DangHoatDong)
        {
            loi = "Tài khoản đã bị khóa.";
            return null;
        }
        return tk;
    }

    // AC-05: chỉ Chủ tạo và khóa tài khoản Nhân viên
    public static KetQuaThaoTac TaoNhanVien(SqliteConnection conn, TaiKhoan nguoiThaoTac, string ten, string matKhau)
    {
        if (nguoiThaoTac.VaiTro != VaiTro.CHU) return KetQuaThaoTac.Loi("Chỉ Chủ mới tạo được tài khoản Nhân viên.");
        ten = (ten ?? "").Trim();
        if (ten.Length < 3 || ten.Length > 30) return KetQuaThaoTac.Loi("Tên đăng nhập từ 3 đến 30 ký tự.");
        if (string.IsNullOrEmpty(matKhau) || matKhau.Length < 6) return KetQuaThaoTac.Loi("Mật khẩu tối thiểu 6 ký tự.");
        if (TaiKhoanRepository.TimTheoTen(conn, ten) != null) return KetQuaThaoTac.Loi("Tên đăng nhập đã tồn tại.");
        try
        {
            TaiKhoanRepository.Them(conn, ten, MatKhau.Bam(matKhau), VaiTro.NHAN_VIEN);
            return new KetQuaThaoTac { ThanhCong = true, ThongBao = "Đã tạo tài khoản Nhân viên." };
        }
        catch (SqliteException e) { return KetQuaThaoTac.Loi("Không lưu được: " + e.Message); }
    }

    public static KetQuaThaoTac DatTrangThai(SqliteConnection conn, TaiKhoan nguoiThaoTac, string ten, bool hoatDong)
    {
        if (nguoiThaoTac.VaiTro != VaiTro.CHU) return KetQuaThaoTac.Loi("Chỉ Chủ mới khóa/mở khóa tài khoản.");
        var tk = TaiKhoanRepository.TimTheoTen(conn, (ten ?? "").Trim());
        if (tk == null) return KetQuaThaoTac.Loi("Không tìm thấy tài khoản.");
        if (tk.VaiTro == VaiTro.CHU) return KetQuaThaoTac.Loi("Không khóa được tài khoản Chủ.");
        TaiKhoanRepository.DatHoatDong(conn, tk.Id, hoatDong);
        return new KetQuaThaoTac { ThanhCong = true, ThongBao = hoatDong ? "Đã mở khóa." : "Đã khóa." };
    }
}