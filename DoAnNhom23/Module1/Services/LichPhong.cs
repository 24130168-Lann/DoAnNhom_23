using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Models;
using DoAnNhom23.Module1.Results;
namespace DoAnNhom23.Module1.Services;

public static class LichPhongService
{
    
    public static LichPhong Lay(Phong phong, KhoangThoiGian xem, List<DatPhong> datPhongs,
                                List<ChiTietDatPhong> chiTiets, int don, DateTime now)
    {
        var datTheoId = datPhongs.ToDictionary(d => d.Id);
        var dong = chiTiets.Where(c => c.PhongId == phong.Id).OrderBy(c => c.Id).ToList();

        var lich = new LichPhong
        {
            SoPhong = phong.SoPhong, Tang = phong.Tang, LoaiPhongId = phong.LoaiPhongId, CheDo = phong.CheDo,
            Mau = SoDoPhongService.TinhMau(phong, xem, dong, datTheoId, now)
        };

        DateTime? tiepTheo = null;
        foreach (var c in dong)
        {
            var dp = datTheoId[c.DatPhongId];
            var k = KiemTraConPhongService.KhoangChiem(c, dp, don);
            if (k == null || k.Den <= now) continue;   // đã qua hoặc không chiếm

            var tt = c.TrangThai();
            lich.CacKhoang.Add(new MucLich
            {
                Tu = k.Tu,
                Den = k.Den == DateTime.MaxValue ? null : k.Den,
                LoaiMuc = tt switch
                {
                    TrangThaiDongPhong.DANG_O => "Đang ở",
                    TrangThaiDongPhong.DA_TRA => "Đang dọn",
                    _ => "Đã đặt"
                },
                MaDatPhong = dp.MaDatPhong
            });

            if (tt == TrangThaiDongPhong.CHUA_NHAN && k.Tu > now && (tiepTheo == null || k.Tu < tiepTheo))
                tiepTheo = k.Tu;
        }

        var dangO = dong.FirstOrDefault(c => c.TrangThai() == TrangThaiDongPhong.DANG_O);
        if (dangO != null)
        {
            var di = datTheoId[dangO.DatPhongId].NgayDi;
            lich.DuKienGiao = di;
            lich.GhiChuDuKien = $"Đang có khách, giờ đi dự kiến {di:dd/MM/yyyy HH:mm}. " +
                                "Chưa phải thời điểm sẵn sàng chắc chắn: chỉ giao sau khi trả phòng và dọn xong.";
        }
        else if (phong.CanDonDep && phong.DonXongLuc > now)
        {
            lich.DuKienGiao = phong.DonXongLuc;
            lich.GhiChuDuKien = $"Đang dọn, xong lúc {phong.DonXongLuc:dd/MM/yyyy HH:mm}.";
        }
        else
        {
            lich.DuKienGiao = now;
            lich.GhiChuDuKien = "Sẵn sàng giao ngay.";
        }
        if (tiepTheo != null)
            lich.GhiChuDuKien += $" Đặt trước tiếp theo từ {tiepTheo:dd/MM/yyyy HH:mm}.";

        return lich;
    }
}