using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using Microsoft.Data.Sqlite;


namespace DoAnNhom23.Module1.Models;
//Nguyễn Thị Hoài Lan
//một phòng trong 1 đặt phòng (dòng phòng)
public class ChiTietDatPhong
{
    public long Id { get; set; }
    public long DatPhongId { get; set; }

    public long LoaiPhongId { get; set; }

    //để trống cho đến khi gán phòng cụ thể
    public long? PhongId { get; set; }

    //giá lưu lúc đặt
    public long GiaMoiDem { get; set; }
    public long GiaMoiGio { get; set; }
    public DateTime? CheckinThucTe { get; set; }

    public DateTime? CheckoutThucTe { get; set; }
    public DateTime? HuyLuc { get; set; }
    public long CocGiuLai { get; set; }
    //chốt lúc checkout (nằm ở module 2), trống trước đó
    public long? TienPhong { get; set; }

    public long? TienDichVu { get; set; }

    public TrangThaiDongPhong TrangThai()
    {
        if (HuyLuc != null) return TrangThaiDongPhong.NO_SHOW;
        if (CheckinThucTe == null) return TrangThaiDongPhong.CHUA_NHAN;
        if (CheckoutThucTe == null) return TrangThaiDongPhong.DANG_O;
        return TrangThaiDongPhong.DA_TRA;
    }
    
    //thêm: bỏ gán đặt phòng khi mà no show
    public static int BoGanPhongTheoDatPhong(SqliteConnection conn, long datPhongId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE CHI_TIET_DAT_PHONG SET phong_id = NULL WHERE dat_phong_id = $id AND checkin_thuc_te IS NULL";
        cmd.Them("$id", datPhongId);
        return cmd.ExecuteNonQuery();
    }

    public static int GhiNoShow(SqliteConnection conn, long chiTietId, DateTime now, long cocGiuLai)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"UPDATE CHI_TIET_DAT_PHONG SET huy_luc = $now, phong_id = NULL, coc_giu_lai = $coc
        WHERE id = $id AND checkin_thuc_te IS NULL AND checkout_thuc_te IS NULL AND huy_luc IS NULL";
        cmd.ThemGio("$now", now);
        cmd.Them("$coc", cocGiuLai);
        cmd.Them("$id", chiTietId);
        return cmd.ExecuteNonQuery();
    }
    
}

