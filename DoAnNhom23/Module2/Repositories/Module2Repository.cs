using Microsoft.Data.Sqlite;
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Repositories;
using DoAnNhom23.Module2.Enums;
using DoAnNhom23.Module2.Models;
using DoAnNhom23.Module2.Results;
using DoAnNhom23.Module2.Services;

namespace DoAnNhom23.Module2.Repositories;

public record PhongLuuTru(long ChiTietId, long DatPhongId, string MaDatPhong, string TenNguoiDat,
    string SoPhong, string TenLoai, DateTime CheckinThucTe, DateTime? CheckoutThucTe, long GiaMoiDem, long GiaMoiGio)
{
    public bool DangO => CheckoutThucTe is null;
    public override string ToString() => $"P.{SoPhong} · {TenLoai} · {TenNguoiDat}";
}

public record DongDichVuHienThi(long Id, string Ten, string? DonVi, int SoLuong, long DonGia,
    DateTime ThoiDiem, bool DaXoa, string? GhiChuXoa, DateTime? ThoiDiemXoa)
{
    public long ThanhTien => (long)SoLuong * DonGia;
}

public record DongPhongHoaDon(string SoPhong, string TenLoai, DateTime? Checkin, DateTime? Checkout,
    long? TienPhong, long? TienDichVu, bool NoShow);

public record DongDichVuHoaDon(string SoPhong, string Ten, string? DonVi, int SoLuong, long DonGia, long ThanhTien);

public record ChiTietHoaDon(KetQuaHoaDon HoaDon, string NguoiDat, List<DongPhongHoaDon> Phongs, List<DongDichVuHoaDon> DichVus);

public record DongChuaThanhToan(KetQuaHoaDon HoaDon, string NguoiDat, string? SoDienThoai);

public record KetQuaTraPhongDaLuu(KetQuaTraPhong TraPhong, long DatPhongId, string MaDatPhong, KetQuaHoaDon? HoaDon);

// Truy cập dữ liệu cho giao diện Module 2. Mọi thao tác ghi chạy trong một transaction.
public static class Module2Repository
{
    // ---------- Tài khoản ----------
    public static (long Id, VaiTro VaiTro)? LayTaiKhoanThaoTac(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, vai_tro FROM TAI_KHOAN WHERE dang_hoat_dong = 1 ORDER BY (vai_tro = 'CHU') DESC, id LIMIT 1";
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return (r.Long("id"), DocVaiTro(r.Chuoi("vai_tro")));
    }

    // DB lưu 'CHU' / 'NHAN_VIEN' (schema.sql) nhưng enum khachSan.VaiTro là Chu / NhanVien nên không dùng Enum.Parse được
    private static VaiTro DocVaiTro(string giaTriDb) => giaTriDb switch
    {
        "CHU" => VaiTro.CHU,
        "NHAN_VIEN" => VaiTro.NHAN_VIEN,
        _ => throw new InvalidOperationException($"Vai trò tài khoản không hợp lệ: {giaTriDb}")
    };

    private static bool TaiKhoanHoatDong(SqliteConnection conn, long id)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM TAI_KHOAN WHERE id = $id AND dang_hoat_dong = 1 AND vai_tro IN ('CHU','NHAN_VIEN')";
        cmd.Them("$id", id);
        return (long)cmd.ExecuteScalar()! > 0;
    }

    // ---------- Phòng ----------
    public static List<PhongLuuTru> LayPhongLuuTru(SqliteConnection conn, long? datPhongId, bool chiDangO)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT c.id, c.dat_phong_id, d.ma_dat_phong, k.ho_ten, p.so_phong, lp.ten_loai,
                   c.checkin_thuc_te, c.checkout_thuc_te, c.gia_moi_dem, c.gia_moi_gio
            FROM CHI_TIET_DAT_PHONG c
              JOIN DAT_PHONG d ON d.id = c.dat_phong_id
              JOIN KHACH_HANG k ON k.id = d.khach_hang_id
              JOIN PHONG p ON p.id = c.phong_id
              JOIN LOAI_PHONG lp ON lp.id = c.loai_phong_id
            WHERE c.checkin_thuc_te IS NOT NULL AND c.huy_luc IS NULL
              AND ($dp IS NULL OR d.id = $dp)
              AND ($dangO = 0 OR c.checkout_thuc_te IS NULL)
            ORDER BY p.so_phong, c.id";
        cmd.Them("$dp", datPhongId);
        cmd.Them("$dangO", chiDangO ? 1 : 0);
        using var r = cmd.ExecuteReader();
        var ds = new List<PhongLuuTru>();
        while (r.Read())
            ds.Add(new PhongLuuTru(r.Long("id"), r.Long("dat_phong_id"), r.Chuoi("ma_dat_phong"), r.Chuoi("ho_ten"),
                r.Chuoi("so_phong"), r.Chuoi("ten_loai"), r.ThoiGian("checkin_thuc_te"), r.ThoiGianNull("checkout_thuc_te"),
                r.Long("gia_moi_dem"), r.Long("gia_moi_gio")));
        return ds;
    }

    private static (DateTime? ci, DateTime? co, DateTime? huy, long gd, long gg, long datPhongId) DocDong(SqliteConnection conn, long ctId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT dat_phong_id, checkin_thuc_te, checkout_thuc_te, huy_luc, gia_moi_dem, gia_moi_gio
                            FROM CHI_TIET_DAT_PHONG WHERE id = $id";
        cmd.Them("$id", ctId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) throw new InvalidOperationException("Không tìm thấy dòng phòng.");
        return (r.ThoiGianNull("checkin_thuc_te"), r.ThoiGianNull("checkout_thuc_te"), r.ThoiGianNull("huy_luc"),
                r.Long("gia_moi_dem"), r.Long("gia_moi_gio"), r.Long("dat_phong_id"));
    }

    private static TrangThaiDongPhong LayTrangThaiDong(SqliteConnection conn, long ctId)
    {
        var d = DocDong(conn, ctId);
        if (d.huy != null) return TrangThaiDongPhong.NO_SHOW;
        if (d.ci == null) return TrangThaiDongPhong.CHUA_NHAN;
        return d.co == null ? TrangThaiDongPhong.DANG_O : TrangThaiDongPhong.DA_TRA;
    }

    // ---------- Dịch vụ (CO-01, CO-02) ----------
    public static List<DichVu> LayDichVuDangBan(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, ten, don_gia, don_vi, dang_ban FROM DICH_VU WHERE dang_ban = 1 ORDER BY id";
        using var r = cmd.ExecuteReader();
        var ds = new List<DichVu>();
        while (r.Read())
            ds.Add(new DichVu { Id = r.Long("id"), Ten = r.Chuoi("ten"), DonGia = r.Long("don_gia"),
                                DonVi = r.ChuoiNull("don_vi"), DangBan = r.Bool("dang_ban") });
        return ds;
    }

    private static DichVu? LayDichVu(SqliteConnection conn, long id)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, ten, don_gia, don_vi, dang_ban FROM DICH_VU WHERE id = $id";
        cmd.Them("$id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new DichVu { Id = r.Long("id"), Ten = r.Chuoi("ten"), DonGia = r.Long("don_gia"),
                            DonVi = r.ChuoiNull("don_vi"), DangBan = r.Bool("dang_ban") };
    }

    public static List<DongDichVuHienThi> LayDichVuCuaDong(SqliteConnection conn, long chiTietId, bool kemDaXoa)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT id, ten_dich_vu_luc_goi, don_vi_luc_goi, so_luong, don_gia, thoi_diem,
                                   da_xoa, ghi_chu_xoa, thoi_diem_xoa
                            FROM CHI_TIET_DICH_VU
                            WHERE chi_tiet_dat_phong_id = $ct AND ($tatCa = 1 OR da_xoa = 0)
                            ORDER BY thoi_diem, id";
        cmd.Them("$ct", chiTietId);
        cmd.Them("$tatCa", kemDaXoa ? 1 : 0);
        using var r = cmd.ExecuteReader();
        var ds = new List<DongDichVuHienThi>();
        while (r.Read())
            ds.Add(new DongDichVuHienThi(r.Long("id"), r.Chuoi("ten_dich_vu_luc_goi"), r.ChuoiNull("don_vi_luc_goi"),
                r.Int("so_luong"), r.Long("don_gia"), r.ThoiGian("thoi_diem"), r.Bool("da_xoa"),
                r.ChuoiNull("ghi_chu_xoa"), r.ThoiGianNull("thoi_diem_xoa")));
        return ds;
    }

    public static KetQuaGoiDichVu GoiDichVu(SqliteConnection conn, VaiTro vaiTro, long taiKhoanId, long chiTietId,
        IReadOnlyList<(long dichVuId, int soLuong)> chon, DateTime now)
    {
        using var tx = conn.BeginTransaction();
        bool hoatDong = TaiKhoanHoatDong(conn, taiKhoanId);
        var trangThai = LayTrangThaiDong(conn, chiTietId);

        var yeuCau = new List<YeuCauGoiDichVu>();
        foreach (var (dvId, sl) in chon)
        {
            var dv = LayDichVu(conn, dvId) ?? throw new InvalidOperationException("Dịch vụ không tồn tại.");
            yeuCau.Add(new YeuCauGoiDichVu(dv.Id, dv.Ten, dv.DonVi, dv.DonGia, dv.DangBan, sl));
        }

        var kq = GoiDichVuService.Tao(vaiTro, taiKhoanId, hoatDong, trangThai, yeuCau, now);
        foreach (var d in kq.CacDong)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO CHI_TIET_DICH_VU
                (chi_tiet_dat_phong_id, dich_vu_id, ten_dich_vu_luc_goi, don_vi_luc_goi, so_luong, don_gia, thoi_diem, tai_khoan_id)
                VALUES ($ct, $dv, $ten, $dvi, $sl, $gia, $td, $tk)";
            cmd.Them("$ct", chiTietId);
            cmd.Them("$dv", d.DichVuId);
            cmd.Them("$ten", d.TenLucGoi);
            cmd.Them("$dvi", d.DonViLucGoi);
            cmd.Them("$sl", d.SoLuong);
            cmd.Them("$gia", d.DonGia);
            cmd.ThemGio("$td", d.ThoiDiem);
            cmd.Them("$tk", d.TaiKhoanId);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
        return kq;
    }

    public static void XoaMem(SqliteConnection conn, VaiTro vaiTro, long taiKhoanId, long dongDichVuId,
        string? ghiChu, DateTime now)
    {
        using var tx = conn.BeginTransaction();
        long ctId; bool daXoa;
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT chi_tiet_dat_phong_id, da_xoa FROM CHI_TIET_DICH_VU WHERE id = $id";
            cmd.Them("$id", dongDichVuId);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) throw new InvalidOperationException("Không tìm thấy dòng dịch vụ.");
            ctId = r.Long("chi_tiet_dat_phong_id");
            daXoa = r.Bool("da_xoa");
        }
        var ghi = GoiDichVuService.KiemTraXoa(vaiTro, LayTrangThaiDong(conn, ctId), daXoa, ghiChu);
        if (!TaiKhoanHoatDong(conn, taiKhoanId))
            throw new UnauthorizedAccessException("Cần tài khoản Nhân viên/Chủ đang hoạt động để xóa dịch vụ.");

        using var up = conn.CreateCommand();
        up.CommandText = @"UPDATE CHI_TIET_DICH_VU
            SET da_xoa = 1, ghi_chu_xoa = $ghi, tai_khoan_xoa_id = $tk, thoi_diem_xoa = $td
            WHERE id = $id AND da_xoa = 0";
        up.Them("$ghi", ghi);
        up.Them("$tk", taiKhoanId);
        up.ThemGio("$td", now);
        up.Them("$id", dongDichVuId);
        if (up.ExecuteNonQuery() == 0) throw new InvalidOperationException("Dòng dịch vụ này đã được xóa.");
        tx.Commit();
    }

    // ---------- Trả phòng (CO-03) ----------
    public static KetQuaTraPhong TinhTraPhong(SqliteConnection conn, long chiTietId, DateTime thoiDiem)
    {
        var d = DocDong(conn, chiTietId);
        var dv = LayDichVuCuaDong(conn, chiTietId, true)
            .Select(x => new DongDichVu(x.Ten, x.SoLuong, x.DonGia, x.DaXoa)).ToList();
        int don = CauHinhRepository.ThoiGianDonPhut(conn);
        var cauHinh = CauHinhGioTra.TuChuoi(CauHinhRepository.LayChuoi(conn, "gio_tra_chuan"));
        return TraPhongService.Tinh(d.ci, d.co, d.huy, d.gd, d.gg, dv, thoiDiem, don, cauHinh);
    }

    public static KetQuaTraPhongDaLuu TraPhong(SqliteConnection conn, long chiTietId, DateTime now)
    {
        using var tx = conn.BeginTransaction();
        var d = DocDong(conn, chiTietId);
        var kq = TinhTraPhong(conn, chiTietId, now);   // tính lại tại thời điểm xác nhận, kiểm tra DANG_O

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"UPDATE CHI_TIET_DAT_PHONG
                SET checkout_thuc_te = $co, tien_phong = $tp, tien_dich_vu = $dv
                WHERE id = $id AND checkout_thuc_te IS NULL AND huy_luc IS NULL";
            cmd.ThemGio("$co", kq.CheckoutThucTe);
            cmd.Them("$tp", kq.TienPhong.TienPhong);
            cmd.Them("$dv", kq.TienDichVu);
            cmd.Them("$id", chiTietId);
            if (cmd.ExecuteNonQuery() == 0) throw new InvalidOperationException("Phòng này đã được trả.");
        }   // trigger tự đặt can_don_dep / don_xong_luc

        var hoaDon = LapHoaDonNeuDuDieuKien(conn, d.datPhongId, now);

        string ma;
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT ma_dat_phong FROM DAT_PHONG WHERE id = $id";
            cmd.Them("$id", d.datPhongId);
            ma = (string)cmd.ExecuteScalar()!;
        }
        tx.Commit();
        return new KetQuaTraPhongDaLuu(kq, d.datPhongId, ma, hoaDon);
    }

    // ---------- Lập hóa đơn (CO-04) ----------
    // Phải gọi trong transaction của người gọi (CO-03 hoặc sau no-show DP-09).
    public static KetQuaHoaDon? LapHoaDonNeuDuDieuKien(SqliteConnection conn, long datPhongId, DateTime now)
    {
        var dat = DocDatPhongTinhHoaDon(conn, datPhongId);
        if (!LapHoaDonService.KiemTraDieuKien(dat).DuDieuKien) return null;
        var kq = LapHoaDonService.Lap(dat, now);

        if (kq.LenhHoan is { } lh)   // HD-07: ghi lệnh hoàn trước INSERT HOA_DON
        {
            using var up = conn.CreateCommand();
            up.CommandText = @"UPDATE DAT_PHONG
                SET tien_coc_hoan = $t, ma_hoan_coc = $m, thoi_diem_hoan_coc = $td, noi_dung_hoan_coc = $nd
                WHERE id = $id";
            up.Them("$t", lh.SoTien);
            up.Them("$m", lh.MaHoanCoc);
            up.ThemGio("$td", lh.ThoiDiem);
            up.Them("$nd", lh.NoiDung);
            up.Them("$id", datPhongId);
            up.ExecuteNonQuery();
        }

        using var ins = conn.CreateCommand();
        ins.CommandText = @"INSERT INTO HOA_DON
            (ma_hoa_don, dat_phong_id, thoi_diem_lap, tong_tien_phong, tong_tien_dich_vu,
             tien_coc_con_lai, so_tien_con_lai, trang_thai, thoi_diem_thanh_toan)
            VALUES ($ma, $dp, $td, $tp, $dv, $coc, $con, $tt, NULL)";
        ins.Them("$ma", kq.MaHoaDon);
        ins.Them("$dp", datPhongId);
        ins.ThemGio("$td", kq.ThoiDiemLap);
        ins.Them("$tp", kq.TongTienPhong);
        ins.Them("$dv", kq.TongTienDichVu);
        ins.Them("$coc", kq.TienCocConLai);
        ins.Them("$con", kq.SoTienConLai);
        ins.Them("$tt", kq.TrangThai.ToString());
        ins.ExecuteNonQuery();                 // trigger chuyển DAT_PHONG sang DA_TRA
        return kq;
    }

    private static DatPhongTinhHoaDon DocDatPhongTinhHoaDon(SqliteConnection conn, long datPhongId)
    {
        string ma, ten; TrangThaiDatPhong tt; bool vl, coHd; long coc; string? tkTen, tkSo, tkBank;
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"SELECT d.ma_dat_phong, k.ho_ten, d.trang_thai, d.la_vang_lai, d.tien_coc,
                       d.tk_hoan_ten, d.tk_hoan_so, d.tk_hoan_ngan_hang,
                       EXISTS (SELECT 1 FROM HOA_DON h WHERE h.dat_phong_id = d.id) AS co_hd
                FROM DAT_PHONG d JOIN KHACH_HANG k ON k.id = d.khach_hang_id WHERE d.id = $id";
            cmd.Them("$id", datPhongId);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) throw new InvalidOperationException("Không tìm thấy đặt phòng.");
            ma = r.Chuoi("ma_dat_phong"); ten = r.Chuoi("ho_ten");
            tt = r.Enum<TrangThaiDatPhong>("trang_thai"); vl = r.Bool("la_vang_lai");
            coc = r.Long("tien_coc"); coHd = r.Bool("co_hd");
            tkTen = r.ChuoiNull("tk_hoan_ten"); tkSo = r.ChuoiNull("tk_hoan_so"); tkBank = r.ChuoiNull("tk_hoan_ngan_hang");
        }

        var dong = new List<DongPhongTinhHoaDon>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"SELECT id, checkin_thuc_te, checkout_thuc_te, huy_luc, coc_giu_lai, tien_phong, tien_dich_vu
                                FROM CHI_TIET_DAT_PHONG WHERE dat_phong_id = $id ORDER BY id";
            cmd.Them("$id", datPhongId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                dong.Add(new DongPhongTinhHoaDon(r.Int("id"), r.ThoiGianNull("checkin_thuc_te"),
                    r.ThoiGianNull("checkout_thuc_te"), r.ThoiGianNull("huy_luc"), r.Long("coc_giu_lai"),
                    r.LongNull("tien_phong"), r.LongNull("tien_dich_vu")));
        }
        return new DatPhongTinhHoaDon(ma, ten, tt, vl, coc, coHd, dong, tkTen, tkSo, tkBank);
    }

    // ---------- Xem hóa đơn (CO-06) ----------
    private const string SelectHoaDon = @"SELECT h.id, h.ma_hoa_don, h.dat_phong_id, h.thoi_diem_lap, h.tong_tien_phong,
            h.tong_tien_dich_vu, h.tien_coc_con_lai, h.so_tien_con_lai, h.trang_thai, h.thoi_diem_thanh_toan,
            d.ma_dat_phong, d.tien_coc, d.tien_coc_hoan, d.ma_hoan_coc, d.thoi_diem_hoan_coc, d.noi_dung_hoan_coc,
            d.tk_hoan_ten, d.tk_hoan_so, d.tk_hoan_ngan_hang, k.ho_ten, k.so_dien_thoai
        FROM HOA_DON h JOIN DAT_PHONG d ON d.id = h.dat_phong_id JOIN KHACH_HANG k ON k.id = d.khach_hang_id ";

    private static (KetQuaHoaDon hd, long datPhongId, string nguoiDat, string? sdt) DocHoaDon(SqliteDataReader r)
    {
        long phong = r.Long("tong_tien_phong"), dv = r.Long("tong_tien_dich_vu");
        long conLai = r.Long("tien_coc_con_lai"), soTien = r.Long("so_tien_con_lai");
        long tongCong = phong + dv;
        LenhHoanCoc? lenh = null;
        var maHoan = r.ChuoiNull("ma_hoan_coc");
        if (maHoan != null)
            lenh = new LenhHoanCoc(maHoan, r.Long("tien_coc_hoan"), r.ThoiGian("thoi_diem_hoan_coc"),
                r.ChuoiNull("noi_dung_hoan_coc") ?? "", r.ChuoiNull("tk_hoan_ten") ?? "",
                r.ChuoiNull("tk_hoan_so") ?? "", r.ChuoiNull("tk_hoan_ngan_hang") ?? "");
        var hd = new KetQuaHoaDon(r.Chuoi("ma_hoa_don"), r.Chuoi("ma_dat_phong"), r.ThoiGian("thoi_diem_lap"),
            phong, dv, tongCong, r.Long("tien_coc") - conLai, conLai, Math.Min(tongCong, conLai), soTien,
            Math.Max(0, -soTien), r.Enum<TrangThaiHoaDon>("trang_thai"), r.ThoiGianNull("thoi_diem_thanh_toan"), lenh);
        return (hd, r.Long("dat_phong_id"), r.Chuoi("ho_ten"), r.ChuoiNull("so_dien_thoai"));
    }

    private static (KetQuaHoaDon hd, long datPhongId, string nguoiDat, string? sdt)? TimHoaDon(
        SqliteConnection conn, string ma, long? datPhongGioiHan)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = SelectHoaDon + "WHERE (d.ma_dat_phong = $ma OR h.ma_hoa_don = $ma) AND ($lim IS NULL OR d.id = $lim)";
        cmd.Them("$ma", ma.Trim());
        cmd.Them("$lim", datPhongGioiHan);
        using var r = cmd.ExecuteReader();
        return r.Read() ? DocHoaDon(r) : null;
    }

    public static ChiTietHoaDon? LayChiTietHoaDon(SqliteConnection conn, string ma, long? datPhongGioiHan)
    {
        var tim = TimHoaDon(conn, ma, datPhongGioiHan);
        if (tim is null) return null;
        var (hd, dpId, nguoi, _) = tim.Value;

        var phongs = new List<DongPhongHoaDon>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"SELECT COALESCE(p.so_phong, '—') AS so_phong, lp.ten_loai, c.checkin_thuc_te,
                       c.checkout_thuc_te, c.tien_phong, c.tien_dich_vu, c.huy_luc
                FROM CHI_TIET_DAT_PHONG c LEFT JOIN PHONG p ON p.id = c.phong_id
                  JOIN LOAI_PHONG lp ON lp.id = c.loai_phong_id
                WHERE c.dat_phong_id = $id ORDER BY c.id";
            cmd.Them("$id", dpId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                phongs.Add(new DongPhongHoaDon(r.Chuoi("so_phong"), r.Chuoi("ten_loai"), r.ThoiGianNull("checkin_thuc_te"),
                    r.ThoiGianNull("checkout_thuc_te"), r.LongNull("tien_phong"), r.LongNull("tien_dich_vu"),
                    r.ThoiGianNull("huy_luc") != null));
        }

        var dvs = new List<DongDichVuHoaDon>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"SELECT COALESCE(p.so_phong, '—') AS so_phong, s.ten_dich_vu_luc_goi, s.don_vi_luc_goi,
                       s.so_luong, s.don_gia
                FROM CHI_TIET_DICH_VU s JOIN CHI_TIET_DAT_PHONG c ON c.id = s.chi_tiet_dat_phong_id
                  LEFT JOIN PHONG p ON p.id = c.phong_id
                WHERE c.dat_phong_id = $id AND s.da_xoa = 0 ORDER BY s.thoi_diem, s.id";
            cmd.Them("$id", dpId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                int sl = r.Int("so_luong"); long gia = r.Long("don_gia");
                dvs.Add(new DongDichVuHoaDon(r.Chuoi("so_phong"), r.Chuoi("ten_dich_vu_luc_goi"),
                    r.ChuoiNull("don_vi_luc_goi"), sl, gia, sl * gia));
            }
        }
        return new ChiTietHoaDon(hd, nguoi, phongs, dvs);
    }

    // ---------- Thanh toán (CO-05) và danh sách chưa thanh toán (CO-08) ----------
    public static KetQuaThanhToan ThanhToan(SqliteConnection conn, string maHoaDon, long? datPhongGioiHan, DateTime now)
    {
        using var tx = conn.BeginTransaction();
        var tim = TimHoaDon(conn, maHoaDon, datPhongGioiHan)
                  ?? throw new InvalidOperationException("Không tìm thấy hóa đơn.");
        var kq = ThanhToanHoaDonService.MoPhongThanhToan(tim.hd, now);   // idempotent
        if (kq.GhiNhanMoi)
        {
            using var up = conn.CreateCommand();
            up.CommandText = @"UPDATE HOA_DON SET trang_thai = 'DA_THANH_TOAN', thoi_diem_thanh_toan = $td
                               WHERE ma_hoa_don = $ma AND trang_thai = 'CHO_THANH_TOAN'";
            up.ThemGio("$td", now);
            up.Them("$ma", tim.hd.MaHoaDon);
            up.ExecuteNonQuery();
        }
        tx.Commit();
        return kq;
    }

    public static List<DongChuaThanhToan> LayHoaDonChuaThanhToan(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = SelectHoaDon + "WHERE h.trang_thai = 'CHO_THANH_TOAN' AND h.so_tien_con_lai > 0 ORDER BY h.thoi_diem_lap DESC";
        using var r = cmd.ExecuteReader();
        var ds = new List<DongChuaThanhToan>();
        while (r.Read())
        {
            var x = DocHoaDon(r);
            ds.Add(new DongChuaThanhToan(x.hd, x.nguoiDat, x.sdt));
        }
        return ds;
    }
}