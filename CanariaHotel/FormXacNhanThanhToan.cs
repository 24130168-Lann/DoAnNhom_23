using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CanariaHotel
{
    /// <summary>
    /// Phương thức thanh toán mà khách chọn trước khi hoàn tất tạo đặt phòng/check-in.
    /// Việc thu tiền thực tế được thực hiện khi lập hóa đơn lúc khách trả phòng.
    /// </summary>
    public enum WalkInPaymentMethod
    {
        CashAtReception,
        BankTransfer
    }

    /// <summary>
    /// Dữ liệu đầy đủ được phát ra khi khách xác nhận đặt phòng và check-in.
    /// Tầng nghiệp vụ có thể nhận sự kiện này để thực hiện giao dịch SQLite.
    /// </summary>
    public sealed class WalkInBookingConfirmationEventArgs : EventArgs
    {
        public RoomSearchRequest Request { get; }
        public IReadOnlyList<AvailableRoomInfo> SelectedRooms { get; }
        public GuestInformationConfirmedEventArgs GuestInformation { get; }
        public WalkInPaymentMethod PaymentMethod { get; }

        public WalkInBookingConfirmationEventArgs(
            RoomSearchRequest request,
            IEnumerable<AvailableRoomInfo> selectedRooms,
            GuestInformationConfirmedEventArgs guestInformation,
            WalkInPaymentMethod paymentMethod)
        {
            Request = request ?? throw new ArgumentNullException(nameof(request));
            SelectedRooms = (selectedRooms ?? throw new ArgumentNullException(nameof(selectedRooms))).ToList().AsReadOnly();
            GuestInformation = guestInformation ?? throw new ArgumentNullException(nameof(guestInformation));
            PaymentMethod = paymentMethod;

            if (SelectedRooms.Count == 0)
                throw new ArgumentException("Danh sách phòng đã chọn không được để trống.", nameof(selectedRooms));
        }
    }

    /// <summary>
    /// Màn hình 04 – Xác nhận và chọn phương thức thanh toán.
    /// Đây là UserControl được hiển thị trong cửa sổ Canaria hiện tại.
    /// Không thu tiền ở bước này; tiền phòng được xác định theo lưu trú thực tế
    /// và thanh toán khi lập hóa đơn lúc khách trả phòng.
    /// </summary>
    public sealed class FormXacNhanThanhToan : UserControl
    {
        private readonly Color _navy = ColorTranslator.FromHtml("#183653");
        private readonly Color _navyDark = ColorTranslator.FromHtml("#142B45");
        private readonly Color _muted = ColorTranslator.FromHtml("#687A91");
        private readonly Color _border = ColorTranslator.FromHtml("#D9E3EF");
        private readonly Color _page = ColorTranslator.FromHtml("#F4F7FB");
        private readonly Color _paleBlue = ColorTranslator.FromHtml("#E8EEF6");
        private const string UiFont = "Segoe UI";
        private const string BrandFont = "Palatino Linotype";

        private readonly RoomSearchRequest _request;
        private readonly List<AvailableRoomInfo> _selectedRooms;
        private readonly GuestInformationConfirmedEventArgs _guestInformation;

        private Image? _logoImage;
        private Image? _bannerImage;
        private Image? _roomImage;

        private Panel _cashCard = null!;
        private Panel _transferCard = null!;
        private WalkInPaymentMethod _selectedMethod = WalkInPaymentMethod.CashAtReception;

        public event EventHandler? BackRequested;
        public event EventHandler<WalkInBookingConfirmationEventArgs>? ConfirmRequested;

        public WalkInPaymentMethod SelectedPaymentMethod => _selectedMethod;

        public FormXacNhanThanhToan(
            RoomSearchRequest request,
            IEnumerable<AvailableRoomInfo> selectedRooms,
            GuestInformationConfirmedEventArgs guestInformation)
        {
            _request = request ?? throw new ArgumentNullException(nameof(request));
            _selectedRooms = (selectedRooms ?? throw new ArgumentNullException(nameof(selectedRooms))).ToList();
            _guestInformation = guestInformation ?? throw new ArgumentNullException(nameof(guestInformation));

            if (_selectedRooms.Count == 0)
                throw new ArgumentException("Phải có ít nhất một phòng được chọn.", nameof(selectedRooms));

            Dock = DockStyle.Fill;
            BackColor = _page;
            Font = new Font(UiFont, 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Inherit;
            DoubleBuffered = true;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            LoadAssets();
            BuildInterface();
            UpdatePaymentCards();
        }

        private void LoadAssets()
        {
            _logoImage = LoadAsset("logoca-crop.png") ?? LoadAsset("logoca.jpg");
            _bannerImage = LoadAsset("sanhkhachsan-banner.jpg") ?? LoadAsset("sanhkhachsan.jpg");

            string? firstRoomType = _selectedRooms.FirstOrDefault()?.RoomType;
            string? roomFile = GetRoomImageFile(firstRoomType);
            if (!string.IsNullOrWhiteSpace(roomFile))
                _roomImage = LoadAsset(roomFile);

            _roomImage ??= LoadAsset("phongkhachsan2.jpg")
                           ?? LoadAsset("phongkhachsan1.jpg")
                           ?? LoadAsset("phongkhachsan.jpg");
        }

        private static string? GetRoomImageFile(string? roomType)
        {
            if (string.IsNullOrWhiteSpace(roomType))
                return null;

            if (roomType.Contains("thường", StringComparison.OrdinalIgnoreCase))
                return "phongkhachsan1.jpg";
            if (roomType.Contains("đôi", StringComparison.OrdinalIgnoreCase))
                return "phongkhachsan2.jpg";
            if (roomType.Contains("tầm trung", StringComparison.OrdinalIgnoreCase))
                return "phongkhachsan3.jpg";
            if (roomType.Contains("VIP", StringComparison.OrdinalIgnoreCase))
                return "phongkhachsan.jpg";

            return null;
        }

        private static Image? LoadAsset(string fileName)
        {
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            var candidates = new List<string>
            {
                Path.Combine(baseDirectory, "Assets", fileName),
                Path.Combine(Environment.CurrentDirectory, "Assets", fileName),
                Path.Combine(baseDirectory, fileName)
            };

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
                catch (IOException)
                {
                    // Thử đường dẫn tiếp theo nếu file ảnh chưa đọc được.
                }
                catch (ArgumentException)
                {
                    // Thử đường dẫn tiếp theo nếu file không phải ảnh hợp lệ.
                }
            }

            return null;
        }

        private void BuildInterface()
        {
            var root = new TableLayoutPanel
            {
                Name = "pnlXacNhanThanhToanRoot",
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
            root.Controls.Add(CanariaScreenChrome.BuildProgress(4), 0, 1);
            root.Controls.Add(BuildMainContent(), 0, 2);
            root.Controls.Add(CanariaScreenChrome.BuildFooter(_page), 0, 3);

            Controls.Add(root);
        }

        private Control BuildMainContent()
        {
            var body = new TableLayoutPanel
            {
                Name = "tlpXacNhanThanhToanBody",
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _page,
                Padding = new Padding(24, 8, 24, 8),
                Margin = Padding.Empty
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            body.Controls.Add(BuildLeftColumn(), 0, 0);
            body.Controls.Add(BuildSummaryColumn(), 1, 0);
            return body;
        }

        private Control BuildLeftColumn()
        {
            var left = new TableLayoutPanel
            {
                Name = "tlpXacNhanThanhToanLeft",
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = _page,
                Margin = new Padding(0, 0, 16, 0),
                Padding = Padding.Empty
            };

            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));

            left.Controls.Add(BuildPageHeading(), 0, 0);
            left.Controls.Add(BuildPaymentMethodPanel(), 0, 1);
            left.Controls.Add(BuildInformationNote(), 0, 2);
            left.Controls.Add(BuildBottomActions(), 0, 3);
            return left;
        }

        private Control BuildPageHeading()
        {
            var host = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _page,
                Margin = Padding.Empty
            };

            var icon = new Label
            {
                Text = "▰",
                Font = new Font(UiFont, 25F, FontStyle.Bold),
                ForeColor = _navy,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(0, 7),
                Size = new Size(54, 42),
                UseMnemonic = false
            };

            var title = new Label
            {
                Text = "Xác nhận & phương thức thanh toán",
                Font = new Font(BrandFont, 22F, FontStyle.Bold),
                ForeColor = _navyDark,
                BackColor = Color.Transparent,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(58, 0),
                Size = new Size(760, 42),
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };

            var subtitle = new Label
            {
                Text = "Quý khách vui lòng chọn phương thức thanh toán khi kết thúc lưu trú",
                Font = new Font(UiFont, 11F, FontStyle.Regular),
                ForeColor = _navy,
                BackColor = Color.Transparent,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(60, 42),
                Size = new Size(780, 27),
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };

            host.Controls.Add(icon);
            host.Controls.Add(title);
            host.Controls.Add(subtitle);
            return host;
        }

        private Control BuildPaymentMethodPanel()
        {
            var outer = new Panel
            {
                Name = "pnlPhuongThucThanhToan",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(8),
                Margin = new Padding(0, 2, 0, 8)
            };

            outer.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(_border, 1.2F);
                e.Graphics.DrawRectangle(pen, 0, 0, Math.Max(0, outer.Width - 1), Math.Max(0, outer.Height - 1));
            };

            var sectionLayout = new TableLayoutPanel
            {
                Name = "tlpPhuongThucThanhToan",
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            sectionLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            sectionLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var band = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _navyDark,
                Margin = Padding.Empty
            };
            var bandTitle = new Label
            {
                Text = "PHƯƠNG THỨC THANH TOÁN",
                Dock = DockStyle.Fill,
                Font = new Font(BrandFont, 15F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(14, 0, 0, 0),
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            band.Controls.Add(bandTitle);

            var choices = new TableLayoutPanel
            {
                Name = "tlpPaymentChoices",
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = new Padding(0, 3, 0, 0)
            };
            choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            _cashCard = BuildPaymentCard(
                "Tiền mặt tại quầy lễ tân",
                "Quý khách thanh toán trực tiếp với nhân viên lễ tân khi kết thúc lưu trú.",
                WalkInPaymentMethod.CashAtReception);

            _transferCard = BuildPaymentCard(
                "Chuyển khoản ngân hàng",
                "Thông tin chuyển khoản sẽ được cung cấp khi lập hóa đơn.",
                WalkInPaymentMethod.BankTransfer);

            choices.Controls.Add(_cashCard, 0, 0);
            choices.Controls.Add(_transferCard, 1, 0);
            sectionLayout.Controls.Add(band, 0, 0);
            sectionLayout.Controls.Add(choices, 0, 1);
            outer.Controls.Add(sectionLayout);
            return outer;
        }

        private Panel BuildPaymentCard(
            string title,
            string description,
            WalkInPaymentMethod method)
        {
            var card = new Panel
            {
                Name = method == WalkInPaymentMethod.CashAtReception ? "pnlTienMat" : "pnlChuyenKhoan",
                Dock = DockStyle.Fill,
                Margin = new Padding(8, 8, 8, 4),
                Padding = new Padding(12, 8, 12, 8),
                BackColor = _selectedMethod == method ? _paleBlue : Color.White,
                Cursor = Cursors.Hand,
                Tag = method
            };

            card.Paint += (_, e) =>
            {
                bool isSelected = _selectedMethod == method;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = CreateRoundedPath(new Rectangle(1, 1, Math.Max(1, card.Width - 3), Math.Max(1, card.Height - 3)), 14);
                using var borderPen = new Pen(isSelected ? _navy : _border, isSelected ? 2F : 1.2F);
                e.Graphics.DrawPath(borderPen, path);

                int radioSize = 24;
                var radio = new Rectangle(card.Width - radioSize - 14, 12, radioSize, radioSize);
                using var radioPen = new Pen(isSelected ? _navy : _muted, 1.4F);
                e.Graphics.DrawEllipse(radioPen, radio);
                if (isSelected)
                {
                    using var radioBrush = new SolidBrush(_navy);
                    e.Graphics.FillEllipse(radioBrush, radio);
                    using var checkFont = new Font(UiFont, 11F, FontStyle.Bold);
                    TextRenderer.DrawText(e.Graphics, "✓", checkFont, radio, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            };

            var iconHost = new Panel
            {
                Dock = DockStyle.Top,
                Height = 112,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            iconHost.Paint += (_, e) =>
            {
                if (method == WalkInPaymentMethod.CashAtReception)
                    DrawCashIcon(e.Graphics, iconHost.ClientRectangle);
                else
                    DrawBankTransferIcon(e.Graphics, iconHost.ClientRectangle);
            };

            var titleLabel = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font(BrandFont, 17F, FontStyle.Bold),
                ForeColor = _navyDark,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false,
                UseCompatibleTextRendering = false,
                Cursor = Cursors.Hand
            };

            var descriptionLabel = new Label
            {
                Text = description,
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 11.5F, FontStyle.Regular),
                ForeColor = _navy,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.TopCenter,
                Padding = new Padding(5, 4, 5, 2),
                UseMnemonic = false,
                UseCompatibleTextRendering = false,
                Cursor = Cursors.Hand
            };

            card.Controls.Add(descriptionLabel);
            card.Controls.Add(titleLabel);
            card.Controls.Add(iconHost);
            AttachClick(card, (_, _) => SelectPaymentMethod(method));
            return card;
        }

        private void SelectPaymentMethod(WalkInPaymentMethod method)
        {
            _selectedMethod = method;
            UpdatePaymentCards();
        }

        private void UpdatePaymentCards()
        {
            if (_cashCard == null || _transferCard == null)
                return;

            _cashCard.BackColor = _selectedMethod == WalkInPaymentMethod.CashAtReception ? _paleBlue : Color.White;
            _transferCard.BackColor = _selectedMethod == WalkInPaymentMethod.BankTransfer ? _paleBlue : Color.White;
            _cashCard.Invalidate(true);
            _transferCard.Invalidate(true);
        }

        private Control BuildInformationNote()
        {
            var note = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _paleBlue,
                Margin = new Padding(0, 2, 0, 3),
                Padding = new Padding(12, 6, 12, 6)
            };

            var icon = new Label
            {
                Text = "ℹ",
                Dock = DockStyle.Left,
                Width = 34,
                Font = new Font(UiFont, 19F, FontStyle.Bold),
                ForeColor = ColorTranslator.FromHtml("#32669C"),
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter
            };

            var text = new Label
            {
                Text = "Tiền phòng được xác định theo thời gian lưu trú thực tế. Quý khách chưa cần thanh toán tại bước này.",
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 10.5F, FontStyle.Regular),
                ForeColor = _navy,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };

            note.Controls.Add(text);
            note.Controls.Add(icon);
            return note;
        }

        private Control BuildBottomActions()
        {
            var actions = new TableLayoutPanel
            {
                Name = "tlpPaymentActions",
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _page,
                Margin = Padding.Empty,
                Padding = new Padding(0, 7, 0, 0)
            };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));

            var backHost = new Panel { Dock = DockStyle.Fill, BackColor = _page };
            var back = MakeButton("‹   Quay lại", false);
            back.Name = "btnQuayLaiThanhToan";
            back.Size = new Size(190, 48);
            back.Location = new Point(0, 0);
            back.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            back.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
            backHost.Controls.Add(back);

            var confirmHost = new Panel { Dock = DockStyle.Fill, BackColor = _page };
            var confirm = MakeButton("Xác nhận đặt phòng & nhận phòng   →", true);
            confirm.Name = "btnXacNhanDatPhongNhanPhong";
            confirm.Size = new Size(470, 50);
            confirm.Location = new Point(0, 0);
            confirm.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            confirm.Click += (_, _) => ConfirmRequested?.Invoke(
                this,
                new WalkInBookingConfirmationEventArgs(
                    _request,
                    _selectedRooms,
                    _guestInformation,
                    _selectedMethod));
            confirmHost.Controls.Add(confirm);
            confirmHost.Resize += (_, _) =>
            {
                int width = Math.Min(470, Math.Max(280, confirmHost.ClientSize.Width - 2));
                confirm.Width = width;
                confirm.Left = Math.Max(0, confirmHost.ClientSize.Width - width);
            };

            actions.Controls.Add(backHost, 0, 0);
            actions.Controls.Add(confirmHost, 1, 0);
            return actions;
        }

        private Control BuildSummaryColumn()
        {
            var host = new Panel
            {
                Name = "pnlPaymentBookingSummary",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10),
                Margin = new Padding(4, 0, 0, 0)
            };
            host.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = CreateRoundedPath(new Rectangle(1, 1, Math.Max(1, host.Width - 3), Math.Max(1, host.Height - 3)), 14);
                using var pen = new Pen(_border, 1.2F);
                e.Graphics.DrawPath(pen, path);
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 9,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 154F));
            for (int i = 0; i < 6; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 9.5F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));

            var heading = new Label
            {
                Text = "TÓM TẮT ĐẶT PHÒNG",
                Dock = DockStyle.Fill,
                Font = new Font(BrandFont, 14F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = _navyDark,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0),
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            layout.Controls.Add(heading, 0, 0);

            var image = new PictureBox
            {
                Name = "picPaymentRoomSummary",
                Dock = DockStyle.Fill,
                BackColor = _paleBlue,
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = _roomImage,
                Margin = new Padding(0, 0, 0, 2)
            };
            layout.Controls.Add(image, 0, 1);

            layout.Controls.Add(BuildSummaryRow("◷", "Hình thức thuê", _request.IsHourly ? "Theo giờ" : "Theo ngày"), 0, 2);
            string types = string.Join(", ", _selectedRooms.Select(x => x.RoomType).Distinct(StringComparer.OrdinalIgnoreCase));
            layout.Controls.Add(BuildSummaryRow("▰", "Loại phòng", types), 0, 3);
            string numbers = string.Join(", ", _selectedRooms.Select(x => x.RoomNumber));
            layout.Controls.Add(BuildSummaryRow("▣", "Phòng đã chọn", numbers), 0, 4);
            layout.Controls.Add(BuildSummaryRow("▦", "Nhận phòng", _request.CheckIn.ToString("HH:mm, dd/MM/yyyy")), 0, 5);
            layout.Controls.Add(BuildSummaryRow("⌛", "Dự kiến trả", _request.ExpectedCheckOut.ToString("HH:mm, dd/MM/yyyy")), 0, 6);
            layout.Controls.Add(BuildSummaryRow("◴", "Thời lượng dự kiến", GetDurationText()), 0, 7);
            layout.Controls.Add(BuildTotalPanel(), 0, 8);

            host.Controls.Add(layout);
            return host;
        }

        private Control BuildSummaryRow(string iconText, string title, string value)
        {
            var row = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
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
            cells.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            cells.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));

            var icon = new Label
            {
                Text = iconText,
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 16F, FontStyle.Regular),
                ForeColor = _navy,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };
            var name = new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 9.5F, FontStyle.Regular),
                ForeColor = _navy,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                UseCompatibleTextRendering = false,
                AutoEllipsis = true
            };
            var content = new Label
            {
                Text = value,
                Dock = DockStyle.Fill,
                Font = new Font(BrandFont, 11F, FontStyle.Bold),
                ForeColor = _navyDark,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false,
                UseCompatibleTextRendering = false,
                AutoEllipsis = true
            };

            cells.Controls.Add(icon, 0, 0);
            cells.Controls.Add(name, 1, 0);
            cells.Controls.Add(content, 2, 0);
            row.Controls.Add(cells);
            row.Paint += (_, e) =>
            {
                using var pen = new Pen(_border, 1F);
                e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
            };
            return row;
        }

        private Control BuildTotalPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _paleBlue,
                Padding = new Padding(9, 6, 9, 4),
                Margin = new Padding(0, 4, 0, 0)
            };

            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 28,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _paleBlue,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));

            var totalTitle = new Label
            {
                Text = "Tổng thanh toán",
                Dock = DockStyle.Fill,
                Font = new Font(BrandFont, 12F, FontStyle.Bold),
                ForeColor = _navyDark,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            var totalValue = new Label
            {
                Text = "Xác định khi trả phòng",
                Dock = DockStyle.Fill,
                Font = new Font(BrandFont, 10.5F, FontStyle.Bold),
                ForeColor = _navyDark,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false,
                AutoEllipsis = true
            };

            top.Controls.Add(totalTitle, 0, 0);
            top.Controls.Add(totalValue, 1, 0);

            var explanation = new Label
            {
                Text = "Dựa trên thời gian lưu trú thực tế và hóa đơn được lập.",
                Dock = DockStyle.Fill,
                Font = new Font(BrandFont, 9.5F, FontStyle.Italic),
                ForeColor = _navy,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };

            panel.Controls.Add(explanation);
            panel.Controls.Add(top);
            return panel;
        }

        private string GetDurationText()
        {
            if (_request.IsHourly)
                return _request.DurationHours.ToString() + " giờ";

            int nights = Math.Max(1, (_request.ExpectedCheckOut.Date - _request.CheckIn.Date).Days);
            return nights.ToString() + " đêm";
        }

        private Button MakeButton(string text, bool primary)
        {
            var button = new Button
            {
                Text = text,
                BackColor = primary ? _navyDark : Color.White,
                ForeColor = primary ? Color.White : _navyDark,
                Font = new Font(primary ? BrandFont : UiFont, primary ? 14F : 11.5F,
                    primary ? FontStyle.Bold : FontStyle.Regular),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleCenter
            };
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = _navy;
            button.FlatAppearance.MouseOverBackColor = primary
                ? ColorTranslator.FromHtml("#234A70")
                : _paleBlue;
            button.FlatAppearance.MouseDownBackColor = _navy;
            return button;
        }

        private static void AttachClick(Control root, EventHandler handler)
        {
            root.Click += handler;
            foreach (Control child in root.Controls)
                AttachClick(child, handler);
        }

        private static void DrawCashIcon(Graphics graphics, Rectangle bounds)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float width = Math.Min(112F, bounds.Width * 0.38F);
            float height = Math.Min(62F, bounds.Height * 0.60F);
            float x = (bounds.Width - width) / 2F;
            float y = (bounds.Height - height) / 2F + 1F;
            var rect = Rectangle.Round(new RectangleF(x, y, width, height));

            using var pen = new Pen(ColorTranslator.FromHtml("#183653"), 3F);
            graphics.DrawRectangle(pen, rect);
            graphics.DrawEllipse(pen, rect.Left + 8, rect.Top + 14, 12, 12);
            graphics.DrawEllipse(pen, rect.Right - 20, rect.Top + 14, 12, 12);
            using var currencyFont = new Font("Segoe UI", 25F, FontStyle.Bold);
            TextRenderer.DrawText(graphics, "₫", currencyFont, rect, ColorTranslator.FromHtml("#183653"),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private static void DrawBankTransferIcon(Graphics graphics, Rectangle bounds)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color color = ColorTranslator.FromHtml("#183653");
            using var pen = new Pen(color, 3F);
            using var fill = new SolidBrush(color);

            int center = bounds.Width / 2;
            int top = Math.Max(10, (bounds.Height - 78) / 2);
            Point[] roof =
            {
                new Point(center - 43, top + 18),
                new Point(center, top),
                new Point(center + 43, top + 18)
            };
            graphics.DrawPolygon(pen, roof);
            graphics.DrawLine(pen, center - 48, top + 23, center + 48, top + 23);
            graphics.DrawLine(pen, center - 48, top + 70, center + 48, top + 70);

            for (int i = -1; i <= 1; i++)
            {
                int x = center + i * 28;
                graphics.DrawRectangle(pen, x - 6, top + 27, 12, 36);
            }

            graphics.DrawLine(pen, center - 53, top + 75, center + 53, top + 75);
            DrawMiniQr(graphics, new Rectangle(center + 48, top + 42, 30, 30), color);
        }

        private static void DrawMiniQr(Graphics graphics, Rectangle bounds, Color color)
        {
            int cell = Math.Max(2, bounds.Width / 9);
            using var brush = new SolidBrush(color);
            int[,] pattern =
            {
                {1,1,1,0,1,0,1,1,1},
                {1,0,1,0,0,1,1,0,1},
                {1,1,1,0,1,0,1,1,1},
                {0,0,0,1,1,1,0,0,0},
                {1,0,1,1,0,1,1,0,1},
                {0,1,0,1,1,0,0,1,0},
                {1,1,1,0,1,1,1,1,0},
                {1,0,1,1,0,0,1,0,1},
                {1,1,1,0,1,1,0,1,1}
            };
            for (int row = 0; row < 9; row++)
            {
                for (int col = 0; col < 9; col++)
                {
                    if (pattern[row, col] == 1)
                        graphics.FillRectangle(brush, bounds.X + col * cell, bounds.Y + row * cell, cell - 1, cell - 1);
                }
            }
        }

        private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            int width = Math.Max(1, bounds.Width);
            int height = Math.Max(1, bounds.Height);
            int diameter = Math.Max(2, Math.Min(radius * 2, Math.Min(width, height)));
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _logoImage?.Dispose();
                _bannerImage?.Dispose();
                _roomImage?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
