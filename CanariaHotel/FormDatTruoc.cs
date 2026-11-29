using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Repositories;
using DoAnNhom23.Module1.Results;
using DoAnNhom23.Module1.Services;

namespace CanariaHotel;

public class FormDatTruoc : Form
{
    private readonly TextBox _ten = new(), _sdt = new(), _soGt = new(),
        _tkTen = new(), _tkSo = new(), _tkNh = new();
    private readonly ComboBox _loaiGt = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker _den = new(), _di = new();
    private readonly List<(long Id, NumericUpDown Num)> _loais = new();

    public FormDatTruoc()
    {
        Text = "Đặt phòng trước";
        Size = new Size(520, 700);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        int y = 14;
        void Dong(string nhan, Control c)
        {
            Controls.Add(new Label { Text = nhan, Left = 16, Top = y + 4, Width = 170 });
            c.Left = 190; c.Top = y; c.Width = 290;
            Controls.Add(c);
            y += 36;
        }

        Dong("Họ tên người đặt", _ten);
        Dong("Số điện thoại", _sdt);
        _loaiGt.Items.AddRange(new object[] { "CCCD", "Hộ chiếu" });
        _loaiGt.SelectedIndex = 0;
        Dong("Loại giấy tờ", _loaiGt);
        Dong("Số giấy tờ", _soGt);

        var now = DongHo.Bay();
        _den.Format = _di.Format = DateTimePickerFormat.Custom;
        _den.CustomFormat = _di.CustomFormat = "dd/MM/yyyy HH:mm";
        _den.Value = now.Date.AddDays(1).AddHours(14);
        _di.Value = now.Date.AddDays(2).AddHours(12);
        Dong("Ngày đến", _den);
        Dong("Ngày đi", _di);

        Controls.Add(new Label { Text = "Số phòng theo loại:", Left = 16, Top = y, AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
        y += 28;
        using (var conn = Db.MoKetNoi())
            foreach (var l in LoaiPhongRepository.LayTatCa(conn))
            {
                var n = new NumericUpDown { Minimum = 0, Maximum = 10, Width = 80 };
                Dong($"{l.TenLoai} ({l.GiaTheoNgay:N0} đ/đêm)", n);
                _loais.Add((l.Id, n));
            }

        Controls.Add(new Label { Text = "Tài khoản nhận hoàn cọc:", Left = 16, Top = y, AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
        y += 28;
        Dong("Tên chủ tài khoản", _tkTen);
        Dong("Số tài khoản", _tkSo);
        Dong("Ngân hàng", _tkNh);

        var ok = new Button { Text = "Giữ chỗ & thanh toán cọc", Left = 190, Top = y + 6, Width = 290, Height = 40 };
        ok.Click += OnTao;
        Controls.Add(ok);
    }

    private void OnTao(object? s, EventArgs e)
    {
        var yc = new YeuCauDatTruoc
        {
            NgayDen = _den.Value, NgayDi = _di.Value,
            NguoiDat = new KhachNhap
            {
                HoTen = _ten.Text, SoDienThoai = _sdt.Text.Trim(),
                LoaiGiayTo = _loaiGt.SelectedIndex == 0 ? LoaiGiayTo.CCCD : LoaiGiayTo.HO_CHIEU,
                SoGiayTo = _soGt.Text.Trim()
            },
            HoanCoc = new ThongTinHoanCoc { TenChuTaiKhoan = _tkTen.Text, SoTaiKhoan = _tkSo.Text, NganHang = _tkNh.Text },
            DanhSach = _loais.Where(x => x.Num.Value > 0)
                .Select(x => new YeuCauLoaiPhong { LoaiPhongId = x.Id, SoLuong = (int)x.Num.Value }).ToList()
        };

        using var conn = Db.MoKetNoi();
        var kq = DatTruocService.Tao(conn, yc, DongHo.Bay());
        if (!kq.ThanhCong)
        {
            MessageBox.Show(kq.ThongBao, "Không đặt được", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        HienQr(kq);
        Close();
    }

    private void HienQr(KetQuaThaoTac kq)
    {
        var f = new Form { Text = "Thanh toán cọc", Size = new Size(380, 520), StartPosition = FormStartPosition.CenterParent,
            Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var pb = new PictureBox { Left = 60, Top = 16, Size = new Size(250, 250), SizeMode = PictureBoxSizeMode.StretchImage,
            Image = VeQrGia(kq.MaDatPhong ?? "DP") };
        var lb = new Label { Left = 16, Top = 278, Width = 340, Height = 110, TextAlign = ContentAlignment.TopCenter,
            Text = $"Mã đặt phòng: {kq.MaDatPhong}\nSố tiền cọc: {kq.TienCoc:N0} đ\n" +
                   $"Nội dung CK: COC {kq.MaDatPhong}\nHạn thanh toán: {kq.HanThanhToan:dd/MM/yyyy HH:mm}" };
        var pay = new Button { Text = "Mô phỏng: đã thanh toán", Left = 16, Top = 400, Width = 200, Height = 40 };
        var later = new Button { Text = "Thanh toán sau", Left = 226, Top = 400, Width = 130, Height = 40, DialogResult = DialogResult.Cancel };
        pay.Click += (_, _) =>
        {
            using var c2 = Db.MoKetNoi();
            var r = DatTruocService.ThanhToanCoc(c2, kq.DatPhongId!.Value, DongHo.Bay());
            MessageBox.Show(r.ThongBao);
            if (r.ThanhCong) f.Close();
        };
        f.Controls.AddRange(new Control[] { pb, lb, pay, later });
        f.ShowDialog(this);
    }

    // QR giả: 3 ô định vị + ô ngẫu nhiên theo mã đặt phòng (chỉ để minh họa)
    private static Bitmap VeQrGia(string seed)
    {
        const int n = 25, px = 10;
        var bmp = new Bitmap(n * px, n * px);
        var rnd = new Random(seed.GetHashCode());
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        bool Finder(int x, int y) => (x < 8 && y < 8) || (x >= n - 8 && y < 8) || (x < 8 && y >= n - 8);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                if (!Finder(x, y) && rnd.Next(2) == 0)
                    g.FillRectangle(Brushes.Black, x * px, y * px, px, px);
        foreach (var (ox, oy) in new[] { (0, 0), (n - 7, 0), (0, n - 7) })
        {
            g.FillRectangle(Brushes.Black, ox * px, oy * px, 7 * px, 7 * px);
            g.FillRectangle(Brushes.White, (ox + 1) * px, (oy + 1) * px, 5 * px, 5 * px);
            g.FillRectangle(Brushes.Black, (ox + 2) * px, (oy + 2) * px, 3 * px, 3 * px);
        }
        return bmp;
    }
}