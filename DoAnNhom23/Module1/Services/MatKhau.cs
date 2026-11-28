using System.Security.Cryptography;
namespace DoAnNhom23.Module1.Services;

public static class MatKhau
{
    private const int VongLap = 100_000;

    public static string Bam(string matKhau)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(matKhau, salt, VongLap, HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(hash);
    }

    public static bool KiemTra(string matKhau, string luu)
    {
        var phan = luu.Split(':');
        if (phan.Length != 2) return false;                 // vd. mật khẩu giả của dữ liệu mẫu
        try
        {
            byte[] salt = Convert.FromBase64String(phan[0]);
            byte[] hash = Convert.FromBase64String(phan[1]);
            byte[] thu = Rfc2898DeriveBytes.Pbkdf2(matKhau, salt, VongLap, HashAlgorithmName.SHA256, hash.Length);
            return CryptographicOperations.FixedTimeEquals(hash, thu);
        }
        catch (FormatException) { return false; }
    }
}