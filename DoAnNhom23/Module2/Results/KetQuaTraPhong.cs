namespace DoAnNhom23.Module2.Results;

public record KetQuaTraPhong(
    DateTime CheckoutThucTe,
    KetQuaTienPhong TienPhong,
    long TienDichVu,
    DateTime DonXongLuc)   // checkout_thuc_te + thoi_gian_don_phut; phòng chuyển vàng (can_don_dep = true)
{
    public long TongTien => checked(TienPhong.TienPhong + TienDichVu);
}