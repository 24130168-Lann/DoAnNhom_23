using System.Globalization;

namespace DoAnNhom23.Module2.Models;

// Cấu hình giờ trả chuẩn (định dạng HH:mm, mặc định 12:00)
public sealed record CauHinhGioTra
{
    public const string TenThamSo = "gio_tra_chuan";

    public static CauHinhGioTra MacDinh { get; } = new(new TimeSpan(12, 0, 0));

    public TimeSpan GioTraChuan { get; }

    public CauHinhGioTra(TimeSpan gioTraChuan)
    {
        GioTraChuan = gioTraChuan;
        KiemTra();
    }
    // Đọc từ chuỗi trong CAU_HINH, ví dụ "12:00"
    public static CauHinhGioTra TuChuoi(string? gioTraChuan)
    {
        var chuoi = gioTraChuan?.Trim();
        if (!TimeSpan.TryParseExact(chuoi, @"hh\:mm", CultureInfo.InvariantCulture, out var gio))
            throw new FormatException(
                $"{TenThamSo} phải có dạng HH:mm, từ 00:00 đến 23:59 (nhận được \"{gioTraChuan}\").");
        return new CauHinhGioTra(gio);
    }
    public void KiemTra()
    {
        if (GioTraChuan < TimeSpan.Zero || GioTraChuan >= TimeSpan.FromDays(1))
            throw new ArgumentOutOfRangeException(nameof(GioTraChuan),
                "Giờ trả chuẩn phải nằm trong một ngày (00:00 đến 23:59).");
       
    }
}