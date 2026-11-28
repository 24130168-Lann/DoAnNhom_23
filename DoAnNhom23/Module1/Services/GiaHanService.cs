using DoAnNhom23.Module1.Enums;
using Microsoft.Data.Sqlite;
using DoAnNhom23.Module1.Models;
using DoAnNhom23.Module1.Repositories;
using DoAnNhom23.Module1.Results;
namespace DoAnNhom23.Module1.Services;

public static class GiaHanService
{
    public static KetQuaThaoTac GiaHan(SqliteConnection conn, long datPhongId, DateTime ngayDiMoi,
                                       DateTime now, long? datPhongDaXacThucId = null)
    {
        now = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);
        ngayDiMoi = new DateTime(ngayDiMoi.Year, ngayDiMoi.Month, ngayDiMoi.Day,
                                 ngayDiMoi.Hour, ngayDiMoi.Minute, ngayDiMoi.Second);

        if (datPhongDaXacThucId != null && datPhongDaXacThucId != datPhongId)
            return KetQuaThaoTac.Loi("Bạn không có quyền thao tác trên đặt phòng này.");

        using var tx = conn.BeginTransaction();
        try
        {
            DongBoService.XuLyHetHanCoc(conn, now);

            var phongs = PhongRepository.LayTatCa(conn);
            var datPhongs = DatPhongRepository.LayTatCa(conn);
            var chiTiets = ChiTietDatPhongRepository.LayTatCa(conn);
            int don = CauHinhRepository.ThoiGianDonPhut(conn);
            var phongTheoId = phongs.ToDictionary(p => p.Id);
            var datTheoId = datPhongs.ToDictionary(d => d.Id);

            var dp = datPhongs.FirstOrDefault(d => d.Id == datPhongId);
            if (dp == null) return KetQuaThaoTac.Loi("Không tìm thấy đặt phòng.");
            if (dp.TrangThai != TrangThaiDatPhong.DA_DAT && dp.TrangThai != TrangThaiDatPhong.DANG_O)
                return KetQuaThaoTac.Loi("Chỉ gia hạn được đặt phòng đã cọc hoặc đang ở.");

            // các dòng còn hiệu lực: chưa check-out, chưa hủy
            var conHieuLuc = chiTiets.Where(c => c.DatPhongId == dp.Id
                                                 && c.CheckoutThucTe == null && c.HuyLuc == null).ToList();
            if (conHieuLuc.Count == 0) return KetQuaThaoTac.Loi("Không còn dòng phòng nào để gia hạn.");
            if (ngayDiMoi <= now) return KetQuaThaoTac.Loi("Thời điểm đi mới phải sau thời điểm hiện tại.");

            bool theoGio = conHieuLuc.Any(c => c.PhongId != null
                                               && phongTheoId[c.PhongId.Value].CheDo == CheDoPhong.THEO_GIO);
            if (theoGio)
            {
                if (ngayDiMoi <= dp.NgayDi)
                    return KetQuaThaoTac.Loi("Giờ đi mới phải lớn hơn giờ đi hiện tại.");
            }
            else
            {
                if (ngayDiMoi.Date <= dp.NgayDi.Date)
                    return KetQuaThaoTac.Loi("Ngày đi mới phải sau ngày đi hiện tại ít nhất một đêm (trả muộn trong ngày được tính ở phần check-out).");

                // DP-02 cho các đêm thêm vào, bỏ qua chính đặt phòng này
                var kt = new YeuCauKiemTra
                {
                    HinhThucThue = CheDoPhong.THEO_NGAY,
                    ThoiDiemDen = dp.NgayDi,
                    ThoiDiemDi = ngayDiMoi,
                    DatPhongDangSuaId = dp.Id,
                    DanhSach = conHieuLuc.GroupBy(c => c.LoaiPhongId)
                        .Select(g => new YeuCauLoaiPhong { LoaiPhongId = g.Key, SoLuong = g.Count() }).ToList()
                };
                var kq = KiemTraConPhongService.KiemTra(kt, phongs, datPhongs, chiTiets, don, now);
                if (!kq.DatDuoc) return KetQuaThaoTac.Loi("Không gia hạn được: " + kq.ThongBao);
            }

            // BR-07: phòng đã gán không được đụng đặt phòng khác trong khoảng thêm vào (kèm thời gian dọn)
            var khoangThem = new KhoangThoiGian(dp.NgayDi, ngayDiMoi.AddMinutes(don));
            foreach (var dong in conHieuLuc.Where(c => c.PhongId != null))
                foreach (var khac in chiTiets.Where(c => c.PhongId == dong.PhongId && c.DatPhongId != dp.Id))
                    if (KiemTraConPhongService.KhoangChiem(khac, datTheoId[khac.DatPhongId], don) is { } k
                        && k.Giao(khoangThem))
                        return KetQuaThaoTac.Loi(
                            $"Không gia hạn được: phòng {phongTheoId[dong.PhongId!.Value].SoPhong} đã có đặt phòng khác từ {k.Tu:dd/MM/yyyy HH:mm}.");

            DatPhongRepository.CapNhatNgayDi(conn, dp.Id, ngayDiMoi);
            tx.Commit();
            return new KetQuaThaoTac { ThanhCong = true, DatPhongId = dp.Id, MaDatPhong = dp.MaDatPhong,
                                       ThongBao = $"Đã gia hạn đến {ngayDiMoi:dd/MM/yyyy HH:mm}." };
        }
        catch (SqliteException e)
        {
            return KetQuaThaoTac.Loi("Không lưu được: " + e.Message);
        }
    }
}
//Chỉ cập nhật ngay_di của đặt phòng (đặc tả: ngày đi nằm ở cấp đặt phòng, nên mọi dòng còn hiệu lực cùng được gia hạn). Dòng đã check-out hoặc no-show giữ nguyên lịch sử.
  //Khoảng đêm thêm vào là [ngày đi cũ, ngày đi mới + thời gian dọn), đúng với khoảng chiếm dụng mà DP-02 đã dùng.
  //Cách phân biệt theo giờ / theo ngày là xem phòng của dòng có thuộc quỹ THEO_GIO không (đặt phòng THEO_GIO chỉ có một dòng).
  //Chưa có phần "cảnh báo rủi ro" khi có đặt phòng khác chưa gán phòng cụ thể (đặc tả nhắc);