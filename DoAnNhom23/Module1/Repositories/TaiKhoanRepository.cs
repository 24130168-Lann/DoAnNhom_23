using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Models;
namespace DoAnNhom23.Module1.Repositories;

public static class TaiKhoanRepository
{
    public static TaiKhoan? TimTheoTen(SqliteConnection conn, string ten)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT id, ten_dang_nhap, mat_khau_bam, vai_tro, dang_hoat_dong
                            FROM TAI_KHOAN WHERE ten_dang_nhap = $ten";
        cmd.Them("$ten", ten);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new TaiKhoan
        {
            Id = r.Long("id"), TenDangNhap = r.Chuoi("ten_dang_nhap"),
            MatKhauBam = r.Chuoi("mat_khau_bam"), VaiTro = r.Enum<VaiTro>("vai_tro"),
            DangHoatDong = r.Bool("dang_hoat_dong")
        };
    }

    public static long Them(SqliteConnection conn, string ten, string matKhauBam, VaiTro vaiTro)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"INSERT INTO TAI_KHOAN (ten_dang_nhap, mat_khau_bam, vai_tro, dang_hoat_dong)
                            VALUES ($ten, $mk, $vt, 1); SELECT last_insert_rowid();";
        cmd.Them("$ten", ten);
        cmd.Them("$mk", matKhauBam);
        cmd.Them("$vt", vaiTro.ToString());
        return (long)cmd.ExecuteScalar()!;
    }

    public static int DatHoatDong(SqliteConnection conn, long id, bool hoatDong)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE TAI_KHOAN SET dang_hoat_dong = $h WHERE id = $id";
        cmd.Them("$h", hoatDong ? 1 : 0);
        cmd.Them("$id", id);
        return cmd.ExecuteNonQuery();
    }

    public static bool CoTaiKhoanChu(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM TAI_KHOAN WHERE vai_tro = 'CHU' LIMIT 1";
        return cmd.ExecuteScalar() != null;
    }
}