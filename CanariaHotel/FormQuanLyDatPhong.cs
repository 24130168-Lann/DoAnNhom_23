using DoAnNhom23;
using DoAnNhom23.Data;
using DoAnNhom23.Module1.Enums;
using DoAnNhom23.Module1.Models;
using DoAnNhom23.Module1.Repositories;
using DoAnNhom23.Module1.Results;
using DoAnNhom23.Module1.Services;

namespace CanariaHotel;

public class FormQuanLyDatPhong : Form
{
    private readonly DataGridView _grid = new();
    private readonly Label _info = new();

    public FormQuanLyDatPhong()
    {
        Text = "Quản lý đặt phòng";
        Size = new Size(960, 560);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10f);

        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.RowHeadersVisible = false;
        _grid.Columns.Add("id", "Id");
        _grid.Columns.Add("ma", "Mã đặt phòng");
        _grid.Columns.Add("den", "Ngày đến");
        _grid.Columns.Add("di", "Ngày đi");
        _grid.Columns.Add("tt", "Trạng thái");
        _grid.Columns.Add("coc", "Tiền cọc");
        _grid.Columns["id"]!.Visible = false;

        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, Padding = new Padding(8) };
        bar.Controls.Add(MakeBtn("Hủy đặt phòng", OnHuy));
        bar.Controls.Add(MakeBtn("Báo đến muộn", OnDenMuon));
        bar.Controls.Add(MakeBtn("Xác nhận không đến", OnKhongDen));
        bar.Controls.Add(MakeBtn("Gia hạn", OnGiaHan));
        bar.Controls.Add(MakeBtn("Làm mới", (_, _) => Nap()));

        _info.Dock = DockStyle.Top;
        _info.Height = 28;
        _info.Padding = new Padding(8, 6, 0, 0);
        _info.Text = "Chọn một đặt phòng rồi bấm thao tác.";

        Controls.Add(_grid);
        Controls.Add(bar);
        Controls.Add(_info);
        Nap();
    }

    private static Button MakeBtn(string text, EventHandler h)
    {
        var b = new Button { Text = text, AutoSize = true, Height = 36, Padding = new Padding(8, 0, 8, 0) };
        b.Click += h;
        return b;
    }

    private void Nap()
    {
        _grid.Rows.Clear();
        using var conn = Db.MoKetNoi();
        var ds = DatPhongRepository.LayTatCa(conn)
            .Where(d => d.TrangThai == TrangThaiDatPhong.CHO_COC
                     || d.TrangThai == TrangThaiDatPhong.DA_DAT
                     || d.TrangThai == TrangThaiDatPhong.DANG_O)
            .OrderBy(d => d.NgayDen);
        foreach (var d in ds)
            _grid.Rows.Add(d.Id, d.MaDatPhong, d.NgayDen.ToString("dd/MM/yyyy HH:mm"),
                           d.NgayDi.ToString("dd/MM/yyyy HH:mm"), d.TrangThai.ToString(), d.TienCoc.ToString("N0"));
    }

    private long? ChonId()
    {
        if (_grid.CurrentRow == null) { MessageBox.Show("Hãy chọn một đặt phòng."); return null; }
        return Convert.ToInt64(_grid.CurrentRow.Cells["id"].Value);
    }

    private void HienKetQua(KetQuaThaoTac kq)
    {
        MessageBox.Show(kq.ThongBao, kq.ThanhCong ? "Thành công" : "Không thực hiện được",
            MessageBoxButtons.OK, kq.ThanhCong ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        if (kq.ThanhCong) Nap();
    }

    
    private void OnHuy(object? s, EventArgs e)
    {
        if (ChonId() is not long id) return;
        var now = DongHo.Bay();
        using var conn = Db.MoKetNoi();
        var dp = DatPhongRepository.LayTatCa(conn).First(d => d.Id == id);

        var f = new Form { Text = "Hủy đặt phòng " + dp.MaDatPhong, Size = new Size(420, 330),
            StartPosition = FormStartPosition.CenterParent, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false };
        var cb = new ComboBox { Left = 16, Top = 36, Width = 370, DropDownStyle = ComboBoxStyle.DropDownList };
        cb.Items.AddRange(new object[] { "Khách hủy", "Khách sạn hủy", "Bất khả kháng" });
        cb.SelectedIndex = 0;
        var note = new TextBox { Left = 16, Top = 96, Width = 370, Height = 70, Multiline = true, MaxLength = 200 };
        var hoan = new Label { Left = 16, Top = 176, Width = 370, Height = 40, ForeColor = Color.DarkGreen };
        var ok = new Button { Text = "Xác nhận hủy", Left = 16, Top = 226, Width = 150, Height = 36 };
        var dong = new Button { Text = "Đóng", Left = 180, Top = 226, Width = 100, Height = 36, DialogResult = DialogResult.Cancel };

        LyDoHuy Ly() => cb.SelectedIndex switch { 1 => LyDoHuy.KHACH_SAN_HUY, 2 => LyDoHuy.BAT_KHA_KHANG, _ => LyDoHuy.KHACH_HUY };
        void CapNhat() => hoan.Text = "Hoàn cọc dự kiến: " +
            HuyDatPhongService.TinhTienHoan(dp.TienCoc, dp.NgayDen, now, Ly(), dp.TrangThai == TrangThaiDatPhong.DA_DAT).ToString("N0") + " đ";
        cb.SelectedIndexChanged += (_, _) => CapNhat();
        CapNhat();

        ok.Click += (_, _) =>
        {
            using var c2 = Db.MoKetNoi();
            var kq = HuyDatPhongService.Huy(c2, id, Ly(), note.Text, DongHo.Bay());
            HienKetQua(kq);
            if (kq.ThanhCong) f.Close();
        };
        f.Controls.AddRange(new Control[] {
            new Label { Text = "Lý do hủy", Left = 16, Top = 14, AutoSize = true }, cb,
            new Label { Text = "Ghi chú (bắt buộc nếu khách sạn hủy / bất khả kháng)", Left = 16, Top = 72, AutoSize = true },
            note, hoan, ok, dong });
        f.ShowDialog(this);
    }

    
    private void OnDenMuon(object? s, EventArgs e)
    {
        if (ChonId() is not long id) return;
        var gio = HoiNgayGio("Giữ phòng đến thời điểm", DongHo.Bay().AddHours(2));
        if (gio == null) return;
        using var conn = Db.MoKetNoi();
        HienKetQua(NoShowService.BaoDenMuon(conn, id, gio.Value, DongHo.Bay()));
    }

    
    private void OnKhongDen(object? s, EventArgs e)
    {
        if (ChonId() is not long id) return;
        using var conn = Db.MoKetNoi();
        var dp = DatPhongRepository.LayTatCa(conn).First(d => d.Id == id);
        long? chiTietId = null;

        if (dp.TrangThai == TrangThaiDatPhong.DANG_O)
        {
            var chua = ChiTietDatPhongRepository.LayTatCa(conn)
                .Where(c => c.DatPhongId == id && c.TrangThai() == TrangThaiDongPhong.CHUA_NHAN).ToList();
            if (chua.Count == 0) { MessageBox.Show("Không có dòng phòng nào chưa đến."); return; }
            chiTietId = ChonDong(chua);
            if (chiTietId == null) return;
        }
        if (MessageBox.Show("Xác nhận khách không đến?", "Xác nhận", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        HienKetQua(NoShowService.XacNhanKhongDen(conn, id, chiTietId, DongHo.Bay()));
    }

    private long? ChonDong(List<ChiTietDatPhong> chua)
    {
        var f = new Form { Text = "Chọn dòng phòng không đến", Size = new Size(380, 160),
            StartPosition = FormStartPosition.CenterParent, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false };
        var cb = new ComboBox { Left = 16, Top = 20, Width = 330, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var c in chua) cb.Items.Add($"Dòng #{c.Id}");
        cb.SelectedIndex = 0;
        var ok = new Button { Text = "OK", Left = 16, Top = 64, Width = 100, Height = 32, DialogResult = DialogResult.OK };
        f.Controls.AddRange(new Control[] { cb, ok });
        f.AcceptButton = ok;
        return f.ShowDialog(this) == DialogResult.OK ? chua[cb.SelectedIndex].Id : null;
    }

    
    private void OnGiaHan(object? s, EventArgs e)
    {
        if (ChonId() is not long id) return;
        using var conn = Db.MoKetNoi();
        var dp = DatPhongRepository.LayTatCa(conn).First(d => d.Id == id);
        var moi = HoiNgayGio("Ngày đi mới", dp.NgayDi.AddDays(1));
        if (moi == null) return;
        HienKetQua(GiaHanService.GiaHan(conn, id, moi.Value, DongHo.Bay()));
    }

    private DateTime? HoiNgayGio(string tieuDe, DateTime macDinh)
    {
        var f = new Form { Text = tieuDe, Size = new Size(380, 160), StartPosition = FormStartPosition.CenterParent,
            Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var dtp = new DateTimePicker { Left = 16, Top = 20, Width = 330, Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd/MM/yyyy HH:mm", Value = macDinh };
        var ok = new Button { Text = "OK", Left = 16, Top = 64, Width = 100, Height = 32, DialogResult = DialogResult.OK };
        f.Controls.AddRange(new Control[] { dtp, ok });
        f.AcceptButton = ok;
        return f.ShowDialog(this) == DialogResult.OK ? dtp.Value : null;
    }
}