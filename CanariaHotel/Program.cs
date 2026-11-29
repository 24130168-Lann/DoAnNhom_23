
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Services;
namespace CanariaHotel;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Db.KhoiTao();
        using (var conn = Db.MoKetNoi())
            TaiKhoanService.DamBaoCoTaiKhoanChu(conn);
        Application.Run(new FormManHinh00());
    }
}
