using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows.Forms;

namespace CanariaHotel
{
    public class FormDatPhongTrucTiep : UserControl
    {
        // Bảng màu lạnh theo đúng concept đã thống nhất: trắng xanh xám + navy.
        private readonly Color _navy = ColorTranslator.FromHtml("#183653");
        private readonly Color _navyDark = ColorTranslator.FromHtml("#142B45");
        private readonly Color _navyMuted = ColorTranslator.FromHtml("#687A91");
        private readonly Color _border = ColorTranslator.FromHtml("#D9E3EF");
        private readonly Color _page = ColorTranslator.FromHtml("#F4F7FB");
        private readonly Color _paleBlue = ColorTranslator.FromHtml("#E8EEF6");
        private readonly Color _selectedFill = ColorTranslator.FromHtml("#F7FAFE");
        private const string FontName = "Segoe UI";

        private DateTime _checkInTime = DoAnNhom23.Data.DongHo.Bay();
        private readonly List<RoomTypeSelection> _roomSelections = new List<RoomTypeSelection>();

        private Panel _hourlyCard = null!;
        private Panel _dailyCard = null!;
        private Panel _roomPreview = null!;
        private RoomImagePanel _roomPreviewPicture = null!;
        private Label _hoursValueLabel = null!;
        private DateTimePicker _returnDateInput = null!;
        private ComboBox _returnTimeInput = null!;

        private Label _summaryMode = null!;
        private Label _summaryRoomType = null!;
        private Label _summaryCheckIn = null!;
        private Label _summaryCheckOut = null!;
        private Label _summaryQuantity = null!;

        private Image? _logoImage;
        private Image? _bannerImage;
        private Image? _standardRoomImage;
        private Image? _doubleRoomImage;
        private Image? _middleRoomImage;
        private Image? _vipRoomImage;

        private bool _hourlySelected = true;
        private int _hours = 1;

        // Form đặt phòng được hiển thị bên trong cửa sổ chính, không mở cửa sổ mới.
        public event EventHandler? BackRequested;
        public event EventHandler<RoomSelectionConfirmedEventArgs>? RoomSelectionConfirmed;

        private Control? _bookingRoot;
        private FormChonPhong? _roomSelectionView;
        private FormThongTinKhach? _guestInformationView;
        private FormXacNhanThanhToan? _paymentConfirmationView;

        // Các sự kiện dữ liệu để tầng nghiệp vụ/SQLite có thể tiếp nhận sau này.
        public event EventHandler<GuestInformationConfirmedEventArgs>? GuestInformationConfirmed;
        public event EventHandler<WalkInBookingConfirmationEventArgs>? BookingAndCheckInConfirmed;

        // Bảng ảnh dùng kiểu Cover: lấp đầy khung, giữ tỷ lệ và crop cân đối.
        private sealed class RoomImagePanel : Panel
        {
            // Dùng field thay vì property để WinForms Designer không cố
            // tuần tự hóa Image/Action khi phân tích UserControl.
            public Image? SourceImage;
            public string PlaceholderText = "Chưa có hình ảnh";
            public Action<Graphics>? OverlayPainter;

            public RoomImagePanel()
            {
                DoubleBuffered = true;
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);

                Rectangle bounds = ClientRectangle;
                if (bounds.Width <= 0 || bounds.Height <= 0)
                    return;

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                if (SourceImage == null)
                {
                    g.Clear(BackColor);
                    using var font = new Font("Segoe UI", 9F, FontStyle.Regular);
                    TextRenderer.DrawText(
                        g,
                        PlaceholderText,
                        font,
                        bounds,
                        ColorTranslator.FromHtml("#687A91"),
                        TextFormatFlags.HorizontalCenter |
                        TextFormatFlags.VerticalCenter |
                        TextFormatFlags.EndEllipsis);
                }
                else
                {
                    float scale = Math.Max(
                        bounds.Width / (float)SourceImage.Width,
                        bounds.Height / (float)SourceImage.Height);

                    float drawWidth = SourceImage.Width * scale;
                    float drawHeight = SourceImage.Height * scale;
                    float x = bounds.X + (bounds.Width - drawWidth) / 2F;
                    float y = bounds.Y + (bounds.Height - drawHeight) / 2F;

                    GraphicsState state = g.Save();
                    g.SetClip(bounds);
                    g.DrawImage(SourceImage, new RectangleF(x, y, drawWidth, drawHeight));
                    g.Restore(state);
                }

                OverlayPainter?.Invoke(g);
            }
        }

        private sealed class RoomTypeSelection
        {
            public string Name { get; set; } = string.Empty;
            public int HourlyPrice { get; set; }
            public int DailyPrice { get; set; }
            public Panel Card { get; set; } = null!;
            public ComboBox Quantity { get; set; } = null!;
            public Panel ImageHost { get; set; } = null!;
            public bool IsSelected { get; set; }
        }

        private enum IconKind
        {
            Bed,
            Clock,
            Calendar,
            Information,
            Room,
            Hourglass
        }

        public FormDatPhongTrucTiep()
        {
            Dock = DockStyle.Fill;
            BackColor = _page;
            Font = new Font(FontName, 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Inherit;
            DoubleBuffered = true;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            LoadImageAssets();
            BuildInterface();
            UpdateSummary();
        }


        private void LoadImageAssets()
        {
            _logoImage = LoadAsset("logoca-crop.png") ?? LoadAsset("logoca.jpg");
            _bannerImage = LoadAsset("sanhkhachsan-banner.jpg") ?? LoadAsset("sanhkhachsan.jpg");

            // Mỗi loại phòng sử dụng một ảnh có sẵn trong Assets.
            _standardRoomImage = LoadAsset("phongkhachsan1.jpg") ?? LoadAsset("phongkhachsan2.jpg");
            _doubleRoomImage = LoadAsset("phongkhachsan2.jpg") ?? LoadAsset("phongkhachsan1.jpg");
            _middleRoomImage = LoadAsset("phongkhachsan3.jpg") ?? LoadAsset("phongkhachsan.jpg");
            _vipRoomImage = LoadAsset("phongkhachsan.jpg") ?? LoadAsset("phongkhachsan3.jpg");
        }

        private Image? LoadAsset(string fileName)
        {
            var candidates = new List<string>();
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;

            candidates.Add(Path.Combine(baseDirectory, "Assets", fileName));
            candidates.Add(Path.Combine(Environment.CurrentDirectory, "Assets", fileName));
            candidates.Add(Path.Combine(baseDirectory, fileName));

            // Khi chạy từ bin/Debug hoặc bin/Release, tìm ngược về thư mục project.
            DirectoryInfo? directory = new DirectoryInfo(baseDirectory);
            for (int level = 0; level < 5 && directory != null; level++)
            {
                candidates.Add(Path.Combine(directory.FullName, "Assets", fileName));
                directory = directory.Parent;
            }

            foreach (string path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(path))
                    continue;

                try
                {
                    using Image source = Image.FromFile(path);
                    return new Bitmap(source);
                }
                catch
                {
                    // Bỏ qua ảnh không đọc được và tiếp tục tìm đường dẫn khác.
                }
            }

            return null;
        }

        // -----------------------------------------------------------------
        // ROOT LAYOUT – chia vùng cố định và vùng co giãn để tránh chồng chữ khi đổi kích thước.
        // -----------------------------------------------------------------
        
        private void BuildInterface()
        {
            var root = new TableLayoutPanel
            {
                Name = "pnlBoCucGoc",
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = _page,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, CanariaScreenChrome.HeaderHeight));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, CanariaScreenChrome.ProgressHeight));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, CanariaScreenChrome.FooterHeight));

            root.Controls.Add(CanariaScreenChrome.BuildHeader(_logoImage, _bannerImage), 0, 0);
            root.Controls.Add(CanariaScreenChrome.BuildProgress(1), 0, 1);
            root.Controls.Add(BuildMainContent(), 0, 2);
            root.Controls.Add(CanariaScreenChrome.BuildFooter(_page), 0, 3);

            _bookingRoot = root;
            Controls.Add(root);
        }

        // -----------------------------------------------------------------
        // PROGRESS INDICATOR
        // -----------------------------------------------------------------
        
        private Control BuildMainContent()
        {
            var body = new TableLayoutPanel
            {
                Name = "pnlNoiDungChinh",
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(26, 6, 26, 6),
                BackColor = _page,
                Margin = Padding.Empty
            };

            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 71F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29F));

            body.Controls.Add(BuildLeftContent(), 0, 0);

            var summaryHost = new Panel
            {
                Name = "pnlKhungTomTat",
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(8, 2, 0, 0),
                Margin = Padding.Empty
            };

            var summary = BuildSummary();
            summary.Dock = DockStyle.Fill;
            summaryHost.Controls.Add(summary);

            body.Controls.Add(summaryHost, 1, 0);
            return body;
        }


        private Control BuildLeftContent()
        {
            // Không dùng một hàng spacer 6% ở giữa vì khi cửa sổ thấp,
            // hàng này lấy mất chiều cao cần thiết của thẻ phòng và chân trang.
            // Hai vùng nội dung chính chia toàn bộ phần chiều cao còn lại.
            var left = new TableLayoutPanel
            {
                Name = "pnlNoiDungBenTrai",
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = _page,
                Padding = new Padding(8, 0, 18, 0),
                Margin = Padding.Empty
            };

            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));

            left.Controls.Add(BuildSectionHeading(), 0, 0);
            left.Controls.Add(BuildRentalCards(), 0, 1);
            left.Controls.Add(BuildRoomHeading(), 0, 2);
            left.Controls.Add(BuildRoomCards(), 0, 3);
            left.Controls.Add(BuildActions(), 0, 4);

            return left;
        }

        private Control BuildSectionHeading()
        {
            var panel = new Panel
            {
                Name = "pnlTieuDeHinhThucThue",
                Dock = DockStyle.Fill,
                BackColor = _page
            };

            var bedIcon = CreateIcon(IconKind.Bed, 34);
            bedIcon.Location = new Point(2, 8);
            bedIcon.Size = new Size(38, 36);

            var title = MakeLabel("Chọn hình thức thuê", 22F, _navy, true);
            title.Font = new Font("Palatino Linotype", 22F, FontStyle.Bold);
            title.Location = new Point(50, 1);
            title.Size = new Size(570, 38);
            title.TextAlign = ContentAlignment.MiddleLeft;

            var clockIcon = CreateIcon(IconKind.Clock, 20);
            clockIcon.Location = new Point(9, 42);
            clockIcon.Size = new Size(20, 20);

            var time = MakeLabel(
                "Thời điểm nhận phòng: " + _checkInTime.ToString("HH:mm 'ngày' dd/MM/yyyy") +
                "   (tự động ghi nhận khi xác nhận)",
                10.1F,
                _navyMuted,
                false);
            time.Location = new Point(42, 39);
            time.Size = new Size(820, 24);
            time.TextAlign = ContentAlignment.MiddleLeft;
            time.AutoEllipsis = true;
            time.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            panel.Resize += (_, _) =>
                time.Width = Math.Max(200, panel.ClientSize.Width - 50);

            panel.Controls.Add(bedIcon);
            panel.Controls.Add(title);
            panel.Controls.Add(clockIcon);
            panel.Controls.Add(time);
            return panel;
        }

        private Control BuildRoomHeading()
        {
            var panel = new Panel
            {
                Name = "pnlTieuDeLoaiPhong",
                Dock = DockStyle.Fill,
                BackColor = _page
            };

            var icon = CreateIcon(IconKind.Bed, 32);
            icon.Location = new Point(1, 6);
            icon.Size = new Size(38, 35);

            var label = MakeLabel("Chọn loại phòng và số lượng", 21F, _navy, true);
            label.Font = new Font("Palatino Linotype", 21F, FontStyle.Bold);
            label.Location = new Point(50, 1);
            label.Size = new Size(620, 43);
            label.TextAlign = ContentAlignment.MiddleLeft;

            panel.Controls.Add(icon);
            panel.Controls.Add(label);
            return panel;
        }

        // -----------------------------------------------------------------
        // RENTAL MODE CARDS
        // -----------------------------------------------------------------
        private Control BuildRentalCards()
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _page,
                Padding = new Padding(2, 0, 2, 0),
                Margin = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            _hourlyCard = BuildHourlyCard();
            _dailyCard = BuildDailyCard();

            grid.Controls.Add(_hourlyCard, 0, 0);
            grid.Controls.Add(_dailyCard, 1, 0);
            SetRentalMode(_hourlySelected);
            return grid;
        }

        private Panel BuildHourlyCard()
        {
            var card = CreateSelectableCard(true);
            card.Name = "pnlThueTheoGio";
            card.Margin = new Padding(4, 2, 10, 2);
            card.Padding = new Padding(12, 8, 12, 8);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                BackColor = Color.Transparent,
                Padding = new Padding(8, 0, 8, 0),
                Margin = Padding.Empty
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var icon = CreateIcon(IconKind.Clock, 36);
            icon.Dock = DockStyle.Fill;

            var title = MakeLabel("Thuê theo giờ", 18.5F, _navy, true);
            title.Font = new Font("Palatino Linotype", 18.5F, FontStyle.Bold);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleCenter;

            var desc = MakeLabel("Phù hợp cho nhu cầu nghỉ ngắn hạn", 10.2F, _navyMuted, false);
            desc.Dock = DockStyle.Fill;
            desc.TextAlign = ContentAlignment.MiddleCenter;

            var hoursTitle = MakeLabel("Số giờ dự kiến lưu trú", 10.2F, _navy, false);
            hoursTitle.Dock = DockStyle.Fill;
            hoursTitle.TextAlign = ContentAlignment.MiddleCenter;

            var stepper = BuildHourStepper();
            stepper.Dock = DockStyle.Fill;

            var notePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };
            var infoIcon = CreateIcon(IconKind.Information, 19);
            infoIcon.Location = new Point(15, 3);
            infoIcon.Size = new Size(18, 18);

            string hourlyNote = GetMaximumHourlyHours() <= 0
                ? "Không còn đủ thời lượng thuê theo giờ trong ngày. Bạn có thể chọn chế độ này, nhưng không thể tiếp tục nếu giờ trả sang ngày mới."
                : "Thời gian trả phòng dự kiến phải trong cùng ngày.";

            var note = MakeLabel(hourlyNote, 9.6F, _navyMuted, false);
            note.Location = new Point(43, 0);
            note.Size = new Size(500, 24);
            note.TextAlign = ContentAlignment.MiddleLeft;
            note.AutoEllipsis = true;

            notePanel.Controls.Add(infoIcon);
            notePanel.Controls.Add(note);
            notePanel.Resize += (_, _) =>
            {
                infoIcon.Left = 14;
                note.Left = 42;
                note.Width = Math.Max(120, notePanel.ClientSize.Width - 54);
            };

            layout.Controls.Add(icon, 0, 0);
            layout.Controls.Add(title, 0, 1);
            layout.Controls.Add(desc, 0, 2);
            layout.Controls.Add(hoursTitle, 0, 3);
            layout.Controls.Add(stepper, 0, 4);
            layout.Controls.Add(notePanel, 0, 5);
            card.Controls.Add(layout);

            AttachCardClick(card, () => SetRentalMode(true), stepper);
            return card;
        }

        private Control BuildHourStepper()
        {
            var host = new Panel
            {
                BackColor = Color.Transparent
            };

            var minus = MakeSmallButton("−");
            var plus = MakeSmallButton("+");

            minus.Size = new Size(54, 30);
            minus.Location = new Point(0, 0);
            minus.Enabled = _hours > 1;
            minus.Click += (_, _) =>
            {
                SetRentalMode(true);
                if (_hours > 1)
                    _hours--;
                UpdateHoursLabel();
                plus.Enabled = _hours < Math.Max(1, GetMaximumHourlyHours());
                minus.Enabled = _hours > 1;
                UpdateSummary();
            };

            var valueBox = new Panel
            {
                Size = new Size(108, 30),
                Location = new Point(54, 0),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            _hoursValueLabel = MakeLabel(_hours.ToString(), 13F, _navy, true);
            _hoursValueLabel.Dock = DockStyle.Fill;
            _hoursValueLabel.TextAlign = ContentAlignment.MiddleCenter;
            valueBox.Controls.Add(_hoursValueLabel);

            plus.Size = new Size(54, 30);
            plus.Location = new Point(162, 0);
            plus.Enabled = _hours < Math.Max(1, GetMaximumHourlyHours());
            plus.Click += (_, _) =>
            {
                SetRentalMode(true);
                int maxHours = Math.Min(12, GetMaximumHourlyHours());
                if (maxHours > 0 && _hours < maxHours)
                    _hours++;
                UpdateHoursLabel();
                plus.Enabled = _hours < Math.Max(1, GetMaximumHourlyHours());
                minus.Enabled = _hours > 1;
                UpdateSummary();
            };

            host.Controls.Add(minus);
            host.Controls.Add(valueBox);
            host.Controls.Add(plus);
            host.Resize += (_, _) =>
            {
                int totalWidth = 216;
                int startX = Math.Max(0, (host.ClientSize.Width - totalWidth) / 2);
                minus.Left = startX;
                valueBox.Left = startX + 54;
                plus.Left = startX + 162;
            };
            return host;
        }

        private void UpdateHoursLabel()
        {
            if (_hoursValueLabel != null)
                _hoursValueLabel.Text = _hours.ToString();
        }

        private Panel BuildDailyCard()
        {
            var card = CreateSelectableCard(false);
            card.Name = "pnlThueTheoNgay";
            card.Margin = new Padding(10, 2, 4, 2);
            card.Padding = new Padding(12, 8, 12, 8);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Color.Transparent,
                Padding = new Padding(8, 0, 8, 2),
                Margin = Padding.Empty
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var icon = CreateIcon(IconKind.Calendar, 36);
            icon.Dock = DockStyle.Fill;

            var title = MakeLabel("Thuê theo ngày", 18.5F, _navy, true);
            title.Font = new Font("Palatino Linotype", 18.5F, FontStyle.Bold);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleCenter;

            var desc = MakeLabel("Nghỉ dưỡng thoải mái, đầy đủ tiện nghi", 10.2F, _navyMuted, false);
            desc.Dock = DockStyle.Fill;
            desc.TextAlign = ContentAlignment.MiddleCenter;

            var labels = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 2, 0, 0)
            };
            labels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            labels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            var dateLabel = MakeLabel("Ngày trả dự kiến", 10.0F, _navy, false);
            dateLabel.Dock = DockStyle.Fill;
            dateLabel.TextAlign = ContentAlignment.BottomLeft;
            dateLabel.Padding = new Padding(12, 0, 0, 3);

            var timeLabel = MakeLabel("Giờ trả dự kiến", 10.0F, _navy, false);
            timeLabel.Dock = DockStyle.Fill;
            timeLabel.TextAlign = ContentAlignment.BottomLeft;
            timeLabel.Padding = new Padding(12, 0, 0, 3);

            labels.Controls.Add(dateLabel, 0, 0);
            labels.Controls.Add(timeLabel, 1, 0);

            var inputs = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            _returnDateInput = new DateTimePicker
            {
                Name = "dtpNgayTraDuKien",
                Dock = DockStyle.Fill,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                MinDate = DateTime.Today,
                Value = DateTime.Today.AddDays(1),
                Font = new Font(FontName, 10.7F),
                CalendarFont = new Font(FontName, 10F),
                Margin = new Padding(7, 2, 10, 2)
            };
            _returnDateInput.ValueChanged += (_, _) => SetRentalMode(false);

            _returnTimeInput = new ComboBox
            {
                Name = "cboGioTraDuKien",
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Standard,
                Font = new Font(FontName, 10.2F),
                BackColor = Color.White,
                Margin = new Padding(10, 2, 7, 2),
                IntegralHeight = false,
                DropDownHeight = 220
            };
            for (int hour = 0; hour < 24; hour++)
                _returnTimeInput.Items.Add(hour.ToString("00") + ":00");
            _returnTimeInput.SelectedItem = "12:00";
            _returnTimeInput.SelectedIndexChanged += (_, _) => SetRentalMode(false);

            inputs.Controls.Add(_returnDateInput, 0, 0);
            inputs.Controls.Add(_returnTimeInput, 1, 0);

            layout.Controls.Add(icon, 0, 0);
            layout.Controls.Add(title, 0, 1);
            layout.Controls.Add(desc, 0, 2);
            layout.Controls.Add(labels, 0, 3);
            layout.Controls.Add(inputs, 0, 4);
            card.Controls.Add(layout);

            AttachCardClick(card, () => SetRentalMode(false), _returnDateInput, _returnTimeInput);
            return card;
        }

        private int GetMaximumHourlyHours()
        {
            // Giới hạn ở 23:59:59.999... để thời điểm trả vẫn thuộc cùng ngày.
            DateTime lastMomentOfDay = _checkInTime.Date.AddDays(1).AddTicks(-1);
            double remainingHours = (lastMomentOfDay - _checkInTime).TotalHours;
            return Math.Max(0, Math.Min(12, (int)Math.Floor(remainingHours)));
        }

        private void SetRentalMode(bool hourly)
        {
            // Không chặn việc chọn thẻ thuê theo giờ dựa trên giờ hệ thống.
            // Điều kiện kết thúc trong cùng ngày được kiểm tra khi khách bấm tiếp tục.
            _hourlySelected = hourly;
            UpdateSelectableCard(_hourlyCard, hourly);
            UpdateSelectableCard(_dailyCard, !hourly);
            UpdateSummary();
        }

        // -----------------------------------------------------------------
        // ROOM TYPE CARDS - CLICK CARD TO SELECT
        // -----------------------------------------------------------------
        private Control BuildRoomCards()
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = _page,
                Padding = new Padding(0, 2, 0, 2),
                Margin = Padding.Empty
            };

            for (int i = 0; i < 4; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

            grid.Controls.Add(CreateRoomCard("Phòng thường", 50000, 300000), 0, 0);
            grid.Controls.Add(CreateRoomCard("Phòng đôi", 70000, 450000), 1, 0);
            grid.Controls.Add(CreateRoomCard("Phòng tầm trung", 110000, 700000), 2, 0);
            grid.Controls.Add(CreateRoomCard("Phòng VIP", 300000, 2000000), 3, 0);

            return grid;
        }

        private Image? GetRoomTypeImage(string name)
        {
            return name switch
            {
                "Phòng thường" => _standardRoomImage,
                "Phòng đôi" => _doubleRoomImage,
                "Phòng tầm trung" => _middleRoomImage,
                "Phòng VIP" => _vipRoomImage,
                _ => null
            };
        }

        
        private Panel CreateRoomCard(string name, int hourlyPrice, int dailyPrice)
        {
            var card = CreateSelectableCard(false);
            card.Name = "pnlThe_" + name.Replace(" ", "");
            card.Margin = new Padding(5, 3, 5, 3);
            card.Padding = new Padding(6);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Color.Transparent,
                Padding = Padding.Empty,
                Margin = Padding.Empty
            };

            // Dành thêm chiều cao cho giá hai dòng và ComboBox để không
            // bị đè lên nhau ở DPI 125%/150%.
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 47F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 17F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 22F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 14F));

            RoomTypeSelection? selection = null;
            Image? roomImage = GetRoomTypeImage(name);

            var imageHost = new RoomImagePanel
            {
                Name = "pnlAnh" + name.Replace(" ", ""),
                SourceImage = roomImage,
                PlaceholderText = "Chưa có ảnh phòng",
                Dock = DockStyle.Fill,
                BackColor = _paleBlue,
                Margin = new Padding(0, 0, 0, 4)
            };

            imageHost.SizeChanged += (_, _) => ApplyRoundedRegion(imageHost, 8);
            imageHost.OverlayPainter = g =>
            {
                if (selection?.IsSelected != true)
                    return;

                var badge = new Rectangle(imageHost.Width - 34, 7, 25, 25);
                using var badgeBrush = new SolidBrush(_navy);
                using var badgePen = new Pen(Color.White, 1.5F);

                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillEllipse(badgeBrush, badge);
                g.DrawEllipse(badgePen, badge);

                using var checkPen = new Pen(Color.White, 2F)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
                g.DrawLines(checkPen, new[]
                {
                    new Point(badge.X + 6, badge.Y + 13),
                    new Point(badge.X + 10, badge.Y + 17),
                    new Point(badge.X + 18, badge.Y + 8)
                });
            };

            var title = MakeLabel(name, 12.5F, _navy, true);
            title.Font = new Font("Palatino Linotype", 12.5F, FontStyle.Bold);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleCenter;
            title.AutoEllipsis = true;

            string hourlyText = hourlyPrice.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + "đ/giờ";
            string dailyText = dailyPrice.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + "đ/ngày";

            var price = MakeLabel(
                hourlyText + Environment.NewLine + dailyText,
                9.8F,
                _navyMuted,
                false);
            price.Dock = DockStyle.Fill;
            price.TextAlign = ContentAlignment.MiddleCenter;

            var quantityHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };

            var quantity = new ComboBox
            {
                Name = "cboSoLuong" + name.Replace(" ", ""),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Standard,
                Width = 138,
                Height = 28,
                Enabled = false,
                Font = new Font(FontName, 9.1F),
                BackColor = Color.White,
                IntegralHeight = false,
                DropDownHeight = 180,
                Margin = Padding.Empty
            };

            quantity.Items.Add("Chọn số lượng");
            for (int count = 1; count <= 5; count++)
                quantity.Items.Add(count.ToString());
            quantity.SelectedIndex = 0;

            quantityHost.Controls.Add(quantity);
            quantityHost.Resize += (_, _) =>
            {
                quantity.Left = Math.Max(0, (quantityHost.ClientSize.Width - quantity.Width) / 2);
                quantity.Top = Math.Max(0, (quantityHost.ClientSize.Height - quantity.Height) / 2);
            };

            selection = new RoomTypeSelection
            {
                Name = name,
                HourlyPrice = hourlyPrice,
                DailyPrice = dailyPrice,
                Card = card,
                Quantity = quantity,
                ImageHost = imageHost,
                IsSelected = false
            };
            _roomSelections.Add(selection);

            quantity.SelectedIndexChanged += (_, _) =>
            {
                int count = Math.Max(0, quantity.SelectedIndex);
                selection.IsSelected = count > 0;
                quantity.Enabled = selection.IsSelected;
                UpdateRoomCardAppearance(selection);
                UpdateSummary();
            };

            layout.Controls.Add(imageHost, 0, 0);
            layout.Controls.Add(title, 0, 1);
            layout.Controls.Add(price, 0, 2);
            layout.Controls.Add(quantityHost, 0, 3);
            card.Controls.Add(layout);

            AttachCardClick(card, () => ToggleRoomType(selection), quantity);
            UpdateRoomCardAppearance(selection);
            return card;
        }

        
        private void ToggleRoomType(RoomTypeSelection selection)
        {
            bool select = !selection.IsSelected;

            if (select)
            {
                selection.IsSelected = true;
                selection.Quantity.Enabled = true;
                if (selection.Quantity.SelectedIndex <= 0)
                    selection.Quantity.SelectedIndex = 1;
            }
            else
            {
                selection.IsSelected = false;
                selection.Quantity.SelectedIndex = 0;
                selection.Quantity.Enabled = false;
            }

            UpdateRoomCardAppearance(selection);
            UpdateSummary();
        }

        private void UpdateRoomCardAppearance(RoomTypeSelection selection)
        {
            selection.Card.Tag = selection.IsSelected;
            selection.Card.BackColor = selection.IsSelected ? _selectedFill : Color.White;
            selection.Card.Invalidate();
            selection.ImageHost?.Invalidate();
        }

        // -----------------------------------------------------------------
        // RIGHT SUMMARY PANEL
        // -----------------------------------------------------------------
        
        private Control BuildSummary()
        {
            var summary = new Panel
            {
                Name = "pnlThongTinThuePhong",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10),
                Margin = Padding.Empty
            };

            summary.SizeChanged += (_, _) => ApplyRoundedRegion(summary, 16);
            summary.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = CreateRoundedRectangle(
                    new Rectangle(1, 1, Math.Max(1, summary.Width - 3), Math.Max(1, summary.Height - 3)), 16);
                using var pen = new Pen(_border, 1.2F);
                e.Graphics.DrawPath(pen, path);
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 204F));
            for (int i = 0; i < 5; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _roomPreview = BuildRoomPreview();
            layout.Controls.Add(_roomPreview, 0, 0);

            layout.Controls.Add(
                CreateSummaryRow(IconKind.Clock, "Hình thức thuê", "Theo giờ", out _summaryMode), 0, 1);
            layout.Controls.Add(
                CreateSummaryRow(IconKind.Bed, "Loại phòng", "Chưa chọn", out _summaryRoomType), 0, 2);
            layout.Controls.Add(
                CreateSummaryRow(IconKind.Hourglass, "Nhận phòng", "", out _summaryCheckIn), 0, 3);
            layout.Controls.Add(
                CreateSummaryRow(IconKind.Clock, "Dự kiến trả", "Chưa xác định", out _summaryCheckOut), 0, 4);
            layout.Controls.Add(
                CreateSummaryRow(IconKind.Room, "Số lượng phòng", "0 phòng", out _summaryQuantity), 0, 5);

            var guidancePanel = new Panel
            {
                Name = "pnlGoiYChonPhong",
                Dock = DockStyle.Fill,
                BackColor = _paleBlue,
                Padding = new Padding(14, 12, 14, 10),
                Margin = new Padding(0, 8, 0, 0)
            };
            guidancePanel.SizeChanged += (_, _) => ApplyRoundedRegion(guidancePanel, 12);

            var infoBadge = new Panel
            {
                Size = new Size(28, 28),
                Location = new Point(12, 12),
                BackColor = _navy
            };
            infoBadge.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var brush = new SolidBrush(_navy);
                e.Graphics.FillEllipse(brush, 1, 1, 26, 26);
                using var font = new Font("Georgia", 14F, FontStyle.Bold);
                TextRenderer.DrawText(
                    e.Graphics,
                    "i",
                    font,
                    new Rectangle(1, 0, 26, 27),
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            var guidanceText = MakeLabel(
                "Chọn thẻ loại phòng để xem hình ảnh và cập nhật thông tin thuê.",
                9.8F,
                _navyMuted,
                false);
            guidanceText.Location = new Point(50, 8);
            guidanceText.Size = new Size(300, 58);
            guidanceText.TextAlign = ContentAlignment.MiddleLeft;
            guidanceText.AutoEllipsis = true;
            guidanceText.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            guidancePanel.Resize += (_, _) =>
                guidanceText.Width = Math.Max(150, guidancePanel.ClientSize.Width - 62);

            guidancePanel.Controls.Add(infoBadge);
            guidancePanel.Controls.Add(guidanceText);
            layout.Controls.Add(guidancePanel, 0, 6);

            summary.Controls.Add(layout);
            return summary;
        }

        
        private Panel BuildRoomPreview()
        {
            var preview = new Panel
            {
                Name = "pnlAnhXemTruoc",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 5)
            };
            preview.SizeChanged += (_, _) => ApplyRoundedRegion(preview, 10);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));

            _roomPreviewPicture = new RoomImagePanel
            {
                Name = "picAnhPhongXemTruoc",
                Dock = DockStyle.Fill,
                BackColor = _paleBlue,
                SourceImage = GetPreviewImage(),
                PlaceholderText = "Chọn loại phòng để xem hình ảnh"
            };

            var caption = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _navy,
                Margin = Padding.Empty
            };

            var captionLabel = MakeLabel("Thông tin thuê phòng", 14.2F, Color.White, true);
            captionLabel.Font = new Font("Palatino Linotype", 14.2F, FontStyle.Bold);
            captionLabel.Dock = DockStyle.Fill;
            captionLabel.Padding = new Padding(12, 0, 0, 0);
            captionLabel.TextAlign = ContentAlignment.MiddleLeft;
            caption.Controls.Add(captionLabel);

            layout.Controls.Add(_roomPreviewPicture, 0, 0);
            layout.Controls.Add(caption, 0, 1);
            preview.Controls.Add(layout);

            return preview;
        }

        
        private Image? GetPreviewImage()
        {
            var selected = _roomSelections.FirstOrDefault(x => x.IsSelected);
            if (selected != null)
                return GetRoomTypeImage(selected.Name);

            // Chưa chọn loại phòng thì để trống, tránh nhầm ảnh của loại mặc định.
            return null;
        }

        
        private Panel CreateSummaryRow(
            IconKind kind,
            string name,
            string initialValue,
            out Label valueLabel)
        {
            var row = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White
            };

            var cells = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            cells.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34F));
            cells.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
            cells.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));

            var icon = CreateIcon(kind, 26);
            icon.Dock = DockStyle.Fill;

            var nameLabel = MakeLabel(name, 9.4F, _navyMuted, false);
            nameLabel.Dock = DockStyle.Fill;
            nameLabel.TextAlign = ContentAlignment.MiddleLeft;
            nameLabel.AutoEllipsis = true;

            valueLabel = MakeLabel(initialValue, 9.4F, _navy, true);
            valueLabel.Dock = DockStyle.Fill;
            valueLabel.TextAlign = ContentAlignment.MiddleRight;
            valueLabel.AutoEllipsis = true;
            valueLabel.Padding = new Padding(2, 0, 3, 0);

            cells.Controls.Add(icon, 0, 0);
            cells.Controls.Add(nameLabel, 1, 0);
            cells.Controls.Add(valueLabel, 2, 0);
            row.Controls.Add(cells);

            var divider = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = _border
            };
            row.Controls.Add(divider);
            divider.BringToFront();

            return row;
        }

        
        private void UpdateSummary()
        {
            if (_summaryMode == null)
                return;

            _summaryMode.Text = _hourlySelected ? "Theo giờ" : "Theo ngày";
            _summaryCheckIn.Text = _checkInTime.ToString("HH:mm dd/MM/yyyy");

            if (_hourlySelected)
            {
                _summaryCheckOut.Text =
                    _checkInTime.AddHours(_hours).ToString("HH:mm dd/MM/yyyy");
            }
            else
            {
                string returnTime = _returnTimeInput?.SelectedItem?.ToString() ?? "12:00";
                _summaryCheckOut.Text =
                    _returnDateInput.Value.ToString("dd/MM/yyyy") + " · " + returnTime;
            }

            var selected = _roomSelections
                .Where(x => x.IsSelected && x.Quantity.SelectedIndex > 0)
                .ToList();

            int total = selected.Sum(x => x.Quantity.SelectedIndex);

            if (selected.Count == 0)
            {
                _summaryRoomType.Text = "Chưa chọn";
            }
            else if (selected.Count == 1)
            {
                _summaryRoomType.Text =
                    selected[0].Name + " × " + selected[0].Quantity.SelectedIndex;
            }
            else
            {
                _summaryRoomType.Text = selected.Count + " loại phòng";
            }

            _summaryQuantity.Text = total + " phòng";

            if (_roomPreviewPicture != null)
            {
                _roomPreviewPicture.SourceImage = GetPreviewImage();
                _roomPreviewPicture.Invalidate();
            }
        }

        private Control BuildActions()
        {
            var grid = new TableLayoutPanel
            {
                Name = "pnlNutDieuHuong",
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _page,
                Padding = new Padding(0, 1, 0, 0),
                Margin = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            var backHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _page
            };

            var backButton = MakeButton("‹   Quay lại", false);
            backButton.Name = "btnQuayLai";
            backButton.Size = new Size(230, 50);
            backButton.Location = new Point(0, 0);
            backButton.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            backButton.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
            backHost.Controls.Add(backButton);

            var nextHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _page
            };

            var checkButton = MakeButton("⌕   Kiểm tra phòng phù hợp   →", true);
            checkButton.Name = "btnKiemTraPhongPhuHop";
            checkButton.Size = new Size(560, 52);
            checkButton.Location = new Point(0, 0);
            checkButton.Anchor = AnchorStyles.Left | AnchorStyles.Top;

            void ResizeCheckButton()
            {
                int availableWidth = Math.Max(280, nextHost.ClientSize.Width - 8);
                checkButton.Width = Math.Min(560, availableWidth);
                checkButton.Left = Math.Max(0, (nextHost.ClientSize.Width - checkButton.Width) / 2);
            }

            nextHost.Resize += (_, _) => ResizeCheckButton();
            ResizeCheckButton();
            nextHost.Controls.Add(checkButton);
            checkButton.Click += (_, _) => ValidateRoomSelection();

            grid.Controls.Add(backHost, 0, 0);
            grid.Controls.Add(nextHost, 1, 0);
            return grid;
        }

        private void ValidateRoomSelection()
        {
            var selected = _roomSelections.Where(x => x.IsSelected && x.Quantity.SelectedIndex > 0).ToList();
            int total = selected.Sum(x => x.Quantity.SelectedIndex);

            if (selected.Count == 0 || total == 0)
            {
                MessageBox.Show(
                    "Vui lòng nhấn chọn ít nhất một thẻ loại phòng và chọn số lượng phòng.",
                    "Chưa chọn loại phòng",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            if (_hourlySelected && total != 1)
            {
                MessageBox.Show(
                    "Đối với hình thức thuê theo giờ, mỗi lượt đặt chỉ áp dụng cho một phòng. Vui lòng chọn một phòng.",
                    "Số lượng phòng chưa phù hợp",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            if (!_hourlySelected && _returnDateInput.Value.Date <= _checkInTime.Date)
            {
                MessageBox.Show(
                    "Ngày trả phòng phải sau ngày nhận phòng.",
                    "Thời gian trả phòng không hợp lệ",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            DateTime expectedDeparture;
            if (_hourlySelected)
            {
                expectedDeparture = _checkInTime.AddHours(_hours);
                if (expectedDeparture.Date != _checkInTime.Date)
                {
                    MessageBox.Show(
                        "Thời gian thuê theo giờ phải kết thúc trong cùng ngày nhận phòng. Vui lòng điều chỉnh số giờ.",
                        "Thời gian thuê không hợp lệ",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }
            }
            else
            {
                string selectedTime = _returnTimeInput.SelectedItem?.ToString() ?? "12:00";
                if (!TimeSpan.TryParse(selectedTime, out TimeSpan returnTime))
                {
                    MessageBox.Show(
                        "Vui lòng chọn giờ trả phòng hợp lệ.",
                        "Giờ trả phòng không hợp lệ",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                expectedDeparture = _returnDateInput.Value.Date.Add(returnTime);
                if (expectedDeparture <= _checkInTime)
                {
                    MessageBox.Show(
                        "Thời điểm trả phòng phải sau thời điểm nhận phòng.",
                        "Thời gian trả phòng không hợp lệ",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }
            }

            var requestedTypes = selected
                .Select(x => new RequestedRoomType(
                    x.Name,
                    x.Quantity.SelectedIndex,
                    x.HourlyPrice,
                    x.DailyPrice))
                .ToList();

            var request = new RoomSearchRequest(
                _hourlySelected,
                _checkInTime,
                expectedDeparture,
                _hourlySelected ? _hours : 0,
                requestedTypes);

            ShowRoomSelection(request);
            string? loiSucChua = KetNoi.KiemTraBuoc1(request);
            if (loiSucChua != null)
            {
                MessageBox.Show(loiSucChua, "Không đủ phòng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        // Hiển thị màn hình chọn phòng trong cùng UserControl, không tạo Form mới.
        private void ShowRoomSelection(RoomSearchRequest request)
        {
            if (_bookingRoot == null)
                return;

            if (_guestInformationView != null)
            {
                Controls.Remove(_guestInformationView);
                _guestInformationView.Dispose();
                _guestInformationView = null;
            }

            if (_roomSelectionView != null)
            {
                Controls.Remove(_roomSelectionView);
                _roomSelectionView.Dispose();
                _roomSelectionView = null;
            }

            _bookingRoot.Visible = false;

            var roomSelection = new FormChonPhong(request, KetNoi.LayPhongTrong(request));

            roomSelection.BackRequested += (_, _) => ReturnToBookingSelection();
            roomSelection.RoomsConfirmed += (_, args) =>
            {
                RoomSelectionConfirmed?.Invoke(this, args);
                ShowGuestInformation(request, args.SelectedRooms);
            };

            _roomSelectionView = roomSelection;
            Controls.Add(roomSelection);
            roomSelection.BringToFront();
        }

        // Bước 03 được nạp vào cùng UserControl; màn hình chọn phòng vẫn được giữ
        // phía sau để khách có thể quay lại mà không mất các phòng đã chọn.
        private void ShowGuestInformation(
            RoomSearchRequest request,
            IReadOnlyList<AvailableRoomInfo> selectedRooms)
        {
            if (_roomSelectionView == null)
                return;

            if (_guestInformationView != null)
            {
                Controls.Remove(_guestInformationView);
                _guestInformationView.Dispose();
                _guestInformationView = null;
            }

            _roomSelectionView.Visible = false;

            var guestInformation = new FormThongTinKhach(request, selectedRooms)
            {
                Dock = DockStyle.Fill,
                Name = "ucThongTinKhachLuuTru"
            };

            guestInformation.BackRequested += (_, _) => ReturnToRoomSelection();
            guestInformation.ContinueRequested += (_, args) =>
            {
                GuestInformationConfirmed?.Invoke(this, args);
                ShowPaymentConfirmation(request, selectedRooms, args);
            };

            _guestInformationView = guestInformation;
            Controls.Add(guestInformation);
            guestInformation.BringToFront();
        }


        // Bước 04 – Xác nhận phương thức thanh toán và hoàn tất xác nhận đặt phòng/check-in.
        // Màn hình 03 được giữ lại phía sau để thao tác Quay lại không làm mất dữ liệu đã nhập.
        private void ShowPaymentConfirmation(
            RoomSearchRequest request,
            IReadOnlyList<AvailableRoomInfo> selectedRooms,
            GuestInformationConfirmedEventArgs guestInformation)
        {
            if (_guestInformationView == null)
                return;

            if (_paymentConfirmationView != null)
            {
                Controls.Remove(_paymentConfirmationView);
                _paymentConfirmationView.Dispose();
                _paymentConfirmationView = null;
            }

            _guestInformationView.Visible = false;

            var paymentScreen = new FormXacNhanThanhToan(request, selectedRooms, guestInformation)
            {
                Dock = DockStyle.Fill,
                Name = "ucXacNhanThanhToan"
            };

            paymentScreen.BackRequested += (_, _) => ReturnToGuestInformation();
            paymentScreen.ConfirmRequested += (_, args) =>
            {
                var kq = KetNoi.TaoDatTrucTiep(args);
                if (!kq.ThanhCong)
                {
                    MessageBox.Show(kq.ThongBao, "Chưa thể nhận phòng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                MessageBox.Show(
                    $"Nhận phòng thành công!\nMã đặt phòng: {kq.MaDatPhong}\nVui lòng gặp nhân viên để nhận chìa khóa.",
                    "Canaria Hotel", MessageBoxButtons.OK, MessageBoxIcon.Information);
                BackRequested?.Invoke(this, EventArgs.Empty);   // về màn hình chính
            };

            _paymentConfirmationView = paymentScreen;
            Controls.Add(paymentScreen);
            paymentScreen.BringToFront();
        }

        private void ReturnToGuestInformation()
        {
            if (_paymentConfirmationView != null)
            {
                FormXacNhanThanhToan oldScreen = _paymentConfirmationView;
                _paymentConfirmationView = null;
                Controls.Remove(oldScreen);
                oldScreen.Dispose();
            }

            if (_guestInformationView != null)
            {
                _guestInformationView.Visible = true;
                _guestInformationView.BringToFront();
            }
        }

        private void ReturnToRoomSelection()
        {
            if (_paymentConfirmationView != null)
            {
                FormXacNhanThanhToan paymentScreen = _paymentConfirmationView;
                _paymentConfirmationView = null;
                Controls.Remove(paymentScreen);
                paymentScreen.Dispose();
            }

            if (_guestInformationView != null)
            {
                FormThongTinKhach oldScreen = _guestInformationView;
                _guestInformationView = null;
                Controls.Remove(oldScreen);
                oldScreen.Dispose();
            }

            if (_roomSelectionView != null)
            {
                _roomSelectionView.Visible = true;
                _roomSelectionView.BringToFront();
            }
        }

        private void ReturnToBookingSelection()
        {
            if (_paymentConfirmationView != null)
            {
                FormXacNhanThanhToan paymentScreen = _paymentConfirmationView;
                _paymentConfirmationView = null;
                Controls.Remove(paymentScreen);
                paymentScreen.Dispose();
            }

            if (_guestInformationView != null)
            {
                FormThongTinKhach guestScreen = _guestInformationView;
                _guestInformationView = null;
                Controls.Remove(guestScreen);
                guestScreen.Dispose();
            }

            if (_roomSelectionView != null)
            {
                FormChonPhong oldScreen = _roomSelectionView;
                _roomSelectionView = null;
                Controls.Remove(oldScreen);
                oldScreen.Dispose();
            }

            if (_bookingRoot != null)
            {
                _bookingRoot.Visible = true;
                _bookingRoot.BringToFront();
            }
        }

        
        private Panel CreateSelectableCard(bool selected)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = selected ? _selectedFill : Color.White,
                Padding = new Padding(5),
                Tag = selected
            };

            card.SizeChanged += (_, _) => ApplyRoundedRegion(card, 13);
            card.Paint += (_, e) =>
            {
                bool isSelected = card.Tag is bool value && value;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = CreateRoundedRectangle(
                    new Rectangle(1, 1, Math.Max(1, card.Width - 3), Math.Max(1, card.Height - 3)), 13);
                using var pen = new Pen(isSelected ? _navy : _border, isSelected ? 1.9F : 1.2F);
                e.Graphics.DrawPath(pen, path);

                if (isSelected)
                {
                    using var brush = new SolidBrush(_navy);
                    e.Graphics.FillEllipse(brush, card.Width - 43, 12, 26, 26);
                    using var font = new Font(FontName, 12F, FontStyle.Bold);
                    TextRenderer.DrawText(e.Graphics, "✓", font,
                        new Rectangle(card.Width - 43, 11, 26, 26), Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };

            return card;
        }

        private void UpdateSelectableCard(Panel card, bool selected)
        {
            if (card == null)
                return;

            card.Tag = selected;
            card.BackColor = selected ? _selectedFill : Color.White;
            card.Invalidate();
        }

        private void ApplyRoundedRegion(Control control, int radius)
        {
            if (control.Width < 2 || control.Height < 2)
                return;

            using var path = CreateRoundedRectangle(
                new Rectangle(0, 0, control.Width, control.Height), radius);
            var region = new Region(path);
            var oldRegion = control.Region;
            control.Region = region;
            oldRegion?.Dispose();
        }

        private GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
        {
            int r = Math.Max(1, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2));
            int d = r * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void AttachCardClick(Panel card, Action action, params Control[] excludedControls)
        {
            var excluded = new HashSet<Control>(excludedControls);

            void Attach(Control control)
            {
                if (excluded.Contains(control))
                    return;

                control.Cursor = Cursors.Hand;
                control.Click += (_, _) => action();

                foreach (Control child in control.Controls)
                    Attach(child);
            }

            Attach(card);
        }

        private Panel CreateIcon(IconKind kind, int size)
        {
            var icon = new Panel
            {
                Size = new Size(size, size),
                BackColor = Color.Transparent
            };

            icon.Paint += (_, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = Math.Min(icon.ClientSize.Width, icon.ClientSize.Height) / 42F;
                if (scale <= 0F) scale = 1F;
                g.TranslateTransform(
                    (icon.ClientSize.Width - 42F * scale) / 2F,
                    (icon.ClientSize.Height - 42F * scale) / 2F);
                g.ScaleTransform(scale, scale);

                using var pen = new Pen(_navy, 2.2F)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };

                switch (kind)
                {
                    case IconKind.Clock:
                        g.DrawEllipse(pen, 7, 7, 28, 28);
                        g.DrawLine(pen, 21, 11, 21, 21);
                        g.DrawLine(pen, 21, 21, 29, 25);
                        break;
                    case IconKind.Calendar:
                        g.DrawRectangle(pen, 7, 10, 28, 25);
                        g.DrawLine(pen, 7, 17, 35, 17);
                        g.DrawLine(pen, 14, 6, 14, 13);
                        g.DrawLine(pen, 28, 6, 28, 13);
                        for (int x = 15; x <= 27; x += 6)
                            for (int y = 23; y <= 29; y += 6)
                                g.DrawEllipse(pen, x - 1, y - 1, 2, 2);
                        break;
                    case IconKind.Bed:
                        g.DrawLine(pen, 5, 31, 37, 31);
                        g.DrawLine(pen, 7, 18, 7, 35);
                        g.DrawLine(pen, 35, 23, 35, 35);
                        g.DrawLine(pen, 7, 24, 35, 24);
                        g.DrawRectangle(pen, 10, 15, 9, 8);
                        g.DrawLine(pen, 19, 22, 35, 22);
                        break;
                    case IconKind.Information:
                        g.DrawEllipse(pen, 8, 8, 26, 26);
                        g.DrawLine(pen, 21, 18, 21, 27);
                        g.DrawEllipse(pen, 20, 12, 2, 2);
                        break;
                    case IconKind.Room:
                        g.DrawRectangle(pen, 8, 8, 26, 26);
                        g.DrawLine(pen, 14, 15, 28, 15);
                        g.DrawLine(pen, 14, 21, 28, 21);
                        g.DrawLine(pen, 14, 27, 28, 27);
                        break;
                    case IconKind.Hourglass:
                        g.DrawLine(pen, 12, 8, 30, 8);
                        g.DrawLine(pen, 12, 34, 30, 34);
                        g.DrawLine(pen, 14, 9, 14, 16);
                        g.DrawLine(pen, 28, 9, 28, 16);
                        g.DrawLine(pen, 14, 16, 21, 22);
                        g.DrawLine(pen, 28, 16, 21, 22);
                        g.DrawLine(pen, 14, 26, 21, 20);
                        g.DrawLine(pen, 28, 26, 21, 20);
                        g.DrawLine(pen, 14, 26, 14, 33);
                        g.DrawLine(pen, 28, 26, 28, 33);
                        break;
                }

                g.ResetTransform();
            };

            return icon;
        }

        private Label MakeLabel(string text, float size, Color color, bool bold)
        {
            return new Label
            {
                Text = text,
                Font = new Font(FontName, size, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = color,
                BackColor = Color.Transparent,
                AutoSize = false,
                UseMnemonic = false,
                UseCompatibleTextRendering = false,
                AutoEllipsis = true
            };
        }

        private Button MakeSmallButton(string text)
        {
            var button = new Button
            {
                Text = text,
                BackColor = _paleBlue,
                ForeColor = _navy,
                Font = new Font(FontName, 15F, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
                Margin = Padding.Empty
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = ColorTranslator.FromHtml("#DCE5EF");
            return button;
        }

        private Button MakeButton(string text, bool primary)
        {
            var button = new Button
            {
                Text = text,
                BackColor = primary ? _navy : Color.White,
                ForeColor = primary ? Color.White : _navy,
                Font = new Font(primary ? "Palatino Linotype" : FontName,
                    primary ? 15.5F : 12.5F,
                    primary ? FontStyle.Bold : FontStyle.Regular),
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleCenter
            };
            button.FlatAppearance.BorderColor = _navy;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.MouseOverBackColor = primary
                ? ColorTranslator.FromHtml("#263E58")
                : ColorTranslator.FromHtml("#F0F3F7");
            button.FlatAppearance.MouseDownBackColor = ColorTranslator.FromHtml("#DCE4ED");
            return button;
        }

        private void DrawImageCover(Graphics graphics, Image image, Rectangle destination, float opacity)
        {
            if (destination.Width <= 0 || destination.Height <= 0)
                return;

            float scale = Math.Max(
                destination.Width / (float)image.Width,
                destination.Height / (float)image.Height);

            float drawWidth = image.Width * scale;
            float drawHeight = image.Height * scale;

            float x = destination.X + (destination.Width - drawWidth) / 2F;
            float y = destination.Y + (destination.Height - drawHeight) / 2F;

            GraphicsState state = graphics.Save();
            graphics.SetClip(destination);

            using var attributes = new ImageAttributes();
            var matrix = new ColorMatrix
            {
                Matrix33 = Math.Max(0F, Math.Min(1F, opacity))
            };
            attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);

            Rectangle destinationRect = Rectangle.Round(
                new RectangleF(x, y, drawWidth, drawHeight));

            graphics.DrawImage(
                image,
                destinationRect,
                0,
                0,
                image.Width,
                image.Height,
                GraphicsUnit.Pixel,
                attributes);

            graphics.Restore(state);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_roomSelectionView != null)
                {
                    _roomSelectionView.Dispose();
                    _roomSelectionView = null;
                }

                _logoImage?.Dispose();
                _bannerImage?.Dispose();
                _standardRoomImage?.Dispose();
                _doubleRoomImage?.Dispose();
                _middleRoomImage?.Dispose();
                _vipRoomImage?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
