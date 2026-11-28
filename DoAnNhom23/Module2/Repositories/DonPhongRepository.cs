using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module2.Results;

namespace DoAnNhom23.Module2.Repositories;

// CO-07 / DN-01..DN-05: đọc và ghi trạng thái dọn của PHONG.
// Việc BẬT dọn khi checkout đã do trigger trg_ctdp_after_checkout_start_cleaning làm trong CO-03.
// Đồng bộ hết hạn dọn hàng loạt (now >= don_xong_luc) dùng Module1.DongBoService.DongBoDonDep(conn, now).
public static class DonPhongRepository
{
    public static TrangThaiDon? LayTrangThai(SqliteConnection conn, long phongId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT can_don_dep, don_xong_luc FROM PHONG WHERE id = $id";
        cmd.Them("$id", phongId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new TrangThaiDon(r.Bool("can_don_dep"), r.ThoiGianNull("don_xong_luc"));
    }

    // Danh sách phòng đang dọn (phòng vàng) cùng giờ dọn xong, để hiện nút "Dọn xong sớm"
    public static List<(long PhongId, string SoPhong, DateTime DonXongLuc)> LayPhongDangDon(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT id, so_phong, don_xong_luc FROM PHONG
                            WHERE can_don_dep = 1 ORDER BY don_xong_luc, so_phong";
        using var r = cmd.ExecuteReader();
        var ds = new List<(long, string, DateTime)>();
        while (r.Read()) ds.Add((r.Long("id"), r.Chuoi("so_phong"), r.ThoiGian("don_xong_luc")));
        return ds;
    }

    // DN-03: dọn xong sớm, chỉ khi phòng còn đang dọn. Trả false nếu phòng không còn vàng (đã đồng bộ/đã xác nhận).
    // Caller kiểm tra quyền bằng DonPhongService.XacNhanDonXongSom rồi mới gọi hàm này, trong cùng transaction.
    public static bool XacNhanDonXongSom(SqliteConnection conn, long phongId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"UPDATE PHONG SET can_don_dep = 0, don_xong_luc = NULL
                            WHERE id = $id AND can_don_dep = 1";
        cmd.Them("$id", phongId);
        return cmd.ExecuteNonQuery() == 1;
    }
}