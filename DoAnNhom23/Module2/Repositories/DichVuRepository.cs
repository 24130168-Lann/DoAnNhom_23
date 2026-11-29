using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module2.Models;

namespace DoAnNhom23.Module2.Repositories;

// Bảng DICH_VU. Module 2 chỉ đọc (danh mục do Chủ quản lý ở Module 4).
public static class DichVuRepository
{
    private const string CacCot = "id, ten, don_gia, don_vi, dang_ban";

    // CO-01: danh mục hiện cho người dùng chọn, chỉ dịch vụ đang bán
    public static List<DichVu> LayDangBan(SqliteConnection conn) => Doc(conn, "WHERE dang_ban = 1");

    public static List<DichVu> LayTatCa(SqliteConnection conn) => Doc(conn, "");

    public static DichVu? TimTheoId(SqliteConnection conn, long id)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT {CacCot} FROM DICH_VU WHERE id = $id";
        cmd.Them("$id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? DocMotDong(r) : null;
    }

    private static List<DichVu> Doc(SqliteConnection conn, string where)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT {CacCot} FROM DICH_VU {where} ORDER BY id";
        using var r = cmd.ExecuteReader();
        var ds = new List<DichVu>();
        while (r.Read()) ds.Add(DocMotDong(r));
        return ds;
    }

    internal static DichVu DocMotDong(SqliteDataReader r) => new DichVu
    {
        Id = r.Long("id"),
        Ten = r.Chuoi("ten"),
        DonGia = r.Long("don_gia"),
        DonVi = r.ChuoiNull("don_vi"),
        DangBan = r.Bool("dang_ban")
    };
}