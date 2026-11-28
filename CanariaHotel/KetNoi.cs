using DoAnNhom23;
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Models;
using DoAnNhom23.Module1.Repositories;
using DoAnNhom23.Module1.Results;
using DoAnNhom23.Module1.Services;

namespace CanariaHotel;

// Cầu nối giữa giao diện (CanariaHotel) và logic (DoAnNhom23). Form chỉ gọi các hàm ở đây.
public static class KetNoi
{
    private static LoaiGiayTo? MapLoai(string? s) => s switch
    {
        "CCCD" => LoaiGiayTo.CCCD,
        "Hộ chiếu" => LoaiGiayTo.HO_CHIEU,
        _ => null
    };

    private static AvailableRoomInfo ToInfo(Phong p, string tenLoai) => new()
    {
        RoomNumber = p.SoPhong,
        RoomType = tenLoai,
        Floor = "Tầng " + p.Tang,
        RoomPool = p.CheDo.ToString(),
        IsAvailable = true
    };

    // ---------- ĐẶT TRỰC TIẾP ----------

    // Bước 1: DP-02. Trả về null nếu đặt được, ngược lại trả thông báo lỗi
    public static string? KiemTraBuoc1(RoomSearchRequest req)
    {
        using var conn = Db.MoKetNoi();
        var now = DongHo.Bay();
        DongBoService.DongBoDonDep(conn, now);
        var du = DuLieuHeThong.Tai(conn);
        var loaiTheoTen = du.LoaiPhongs.ToDictionary(l => l.TenLoai, StringComparer.OrdinalIgnoreCase);

        var kt = new YeuCauKiemTra
        {
            HinhThucThue = req.IsHourly ? CheDoPhong.THEO_GIO : CheDoPhong.THEO_NGAY,
            ThoiDiemDen = now,
            ThoiDiemDi = req.ExpectedCheckOut,
            DanhSach = req.RequestedTypes
                .Select(t => new YeuCauLoaiPhong { LoaiPhongId = loaiTheoTen[t.Name].Id, SoLuong = t.Quantity })
                .ToList()
        };
        var kq = KiemTraConPhongService.KiemTra(kt, du.Phongs, du.DatPhongs, du.ChiTiets, du.ThoiGianDon, now);
        return kq.DatDuoc ? null : kq.ThongBao;
    }

    // Bước 2: danh sách phòng trống thật để khách chọn
    public static List<AvailableRoomInfo> LayPhongTrong(RoomSearchRequest req)
    {
        using var conn = Db.MoKetNoi();
        var now = DongHo.Bay();
        DongBoService.DongBoDonDep(conn, now);
        var du = DuLieuHeThong.Tai(conn);
        var cheDo = req.IsHourly ? CheDoPhong.THEO_GIO : CheDoPhong.THEO_NGAY;

        var ds = new List<AvailableRoomInfo>();
        foreach (var l in du.LoaiPhongs.Where(l => req.RequestedTypes.Any(
                     t => string.Equals(t.Name, l.TenLoai, StringComparison.OrdinalIgnoreCase))))
            foreach (var p in KhachVangLaiService.LietKePhongTrong(
                         cheDo, l.Id, now, req.ExpectedCheckOut,
                         du.Phongs, du.DatPhongs, du.ChiTiets, du.ThoiGianDon))
                ds.Add(ToInfo(p, l.TenLoai));
        return ds;
    }

    // Bước 4: ghi đặt phòng + nhận phòng
    public static KetQuaThaoTac TaoDatTrucTiep(WalkInBookingConfirmationEventArgs a)
    {
        using var conn = Db.MoKetNoi();
        var now = DongHo.Bay();
        DongBoService.DongBoDonDep(conn, now);
        var phongTheoSo = PhongRepository.LayTatCa(conn).ToDictionary(p => p.SoPhong);
        var nguoi = a.GuestInformation.BookingPerson;

        var yc = new YeuCauVangLai
        {
            HinhThucThue = a.Request.IsHourly ? CheDoPhong.THEO_GIO : CheDoPhong.THEO_NGAY,
            NgayDiDuKien = a.Request.ExpectedCheckOut,
            NguoiDat = new KhachNhap
            {
                HoTen = nguoi.FullName,
                SoDienThoai = nguoi.PhoneNumber,
                LoaiGiayTo = MapLoai(nguoi.DocumentType),
                SoGiayTo = nguoi.DocumentNumber
            }
        };

        foreach (var r in a.SelectedRooms)
        {
            if (!phongTheoSo.TryGetValue(r.RoomNumber, out var p))
                return KetQuaThaoTac.Loi($"Phòng {r.RoomNumber} không tồn tại.");

            var pc = new PhongChon { PhongId = p.Id };
            var nhom = a.GuestInformation.RoomOccupants.FirstOrDefault(g => g.Room.RoomNumber == r.RoomNumber);
            if (nhom != null)
                foreach (var o in nhom.Occupants)
                    pc.KhachO.Add(new KhachNhap
                    {
                        HoTen = o.FullName,
                        LoaiGiayTo = MapLoai(o.DocumentType),
                        SoGiayTo = o.DocumentNumber
                    });
            yc.PhongChons.Add(pc);
        }
        return KhachVangLaiService.Tao(conn, yc, now);
    }

    // ---------- CHECK-IN ĐẶT TRƯỚC ----------

    public static void TraCuuCheckIn(FormCheckInDatTruoc screen, ReservationLookupRequestedEventArgs a)
    {
        using var conn = Db.MoKetNoi();
        var now = DongHo.Bay();
        DongBoService.XuLyHetHanCoc(conn, now);
        DongBoService.DongBoDonDep(conn, now);

        var dp = TraCuuService.XacThucKhach(conn, a.BookerName, a.DocumentNumber, a.BookingCode, a.PhoneNumber);
        if (dp == null)
        {
            screen.ShowLookupError("Không tìm thấy đặt phòng phù hợp. Vui lòng kiểm tra lại thông tin hoặc liên hệ quầy lễ tân.");
            return;
        }

        var du = DuLieuHeThong.Tai(conn);
        var loaiTheoId = du.LoaiPhongs.ToDictionary(l => l.Id);
        var phongTheoId = du.Phongs.ToDictionary(p => p.Id);
        var dongs = du.ChiTiets
            .Where(c => c.DatPhongId == dp.Id && c.TrangThai() == TrangThaiDongPhong.CHUA_NHAN)
            .OrderBy(c => c.Id).ToList();
        if (dongs.Count == 0)
        {
            screen.ShowLookupError("Đặt phòng này không còn phòng nào chờ check-in.");
            return;
        }

        var lines = dongs.Select(c =>
        {
            string tenLoai = loaiTheoId[c.LoaiPhongId].TenLoai;
            var phongCheckIn = CheckInService.LietKePhongCheckIn(
                c, dp, now, du.Phongs, du.DatPhongs, du.ChiTiets, du.ThoiGianDon);
            return new PrebookedRoomLineInfo(
                (int)c.Id, tenLoai,
                phongCheckIn.Select(p => ToInfo(p, tenLoai)),
                c.PhongId != null ? phongTheoId[c.PhongId.Value].SoPhong : null);
        }).ToList();

        screen.ShowReservationResult(new PrebookedReservationInfo(
            dp.MaDatPhong, a.BookerName, a.PhoneNumber, a.DocumentType, a.DocumentNumber,
            dp.NgayDen, dp.NgayDi, dp.TienCoc, dp.TrangThai.ToString(), lines));
    }

    public static void ThucHienCheckIn(FormCheckInDatTruoc screen, CheckInRequestedEventArgs a)
    {
        using var conn = Db.MoKetNoi();
        var now = DongHo.Bay();
        var phongTheoSo = PhongRepository.LayTatCa(conn).ToDictionary(p => p.SoPhong);
        var dp = DatPhongRepository.LayTatCa(conn).FirstOrDefault(d => d.MaDatPhong == a.Reservation.BookingCode);
        if (dp == null) { screen.RejectCheckIn("Không tìm thấy đặt phòng."); return; }

        foreach (var (chiTietId, phong) in a.SelectedRooms)
        {
            var khach = new List<KhachNhap>();
            if (a.GuestsByRoomLine.TryGetValue(chiTietId, out var gs))
                foreach (var g in gs)
                    khach.Add(new KhachNhap
                    {
                        HoTen = g.FullName,
                        LoaiGiayTo = MapLoai(g.DocumentType),
                        SoGiayTo = g.DocumentNumber
                    });

            var kq = CheckInService.CheckIn(conn, chiTietId, phongTheoSo[phong.RoomNumber].Id, khach, now, dp.Id);
            if (!kq.ThanhCong) { screen.RejectCheckIn(kq.ThongBao); return; }
        }
        screen.CompleteCheckIn();
    }
}