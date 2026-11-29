using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module2.Enums;

namespace DoAnNhom23.Module2.Repositories;

public record TaiKhoanThaoTac(long Id, VaiTro VaiTro, bool DangHoatDong);

// Chỉ đọc đủ để GoiDichVuService biết tài khoản có đang hoạt động không (IT-18).
// Quản lý tài khoản (tạo/khóa) thuộc Module 4.
public static class TaiKhoanRepository
{
    public static TaiKhoanThaoTac? TimTheoId(SqliteConnection conn, long id)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, vai_tro, dang_hoat_dong FROM TAI_KHOAN WHERE id = $id";
        cmd.Them("$id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new TaiKhoanThaoTac(r.Long("id"), r.Enum<VaiTro>("vai_tro"), r.Bool("dang_hoat_dong"));
    }
}