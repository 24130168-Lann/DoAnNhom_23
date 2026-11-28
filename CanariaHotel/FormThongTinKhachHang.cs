using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CanariaHotel
{
    public sealed class BookingPersonInfo
    {
        public string FullName { get; }
        public string PhoneNumber { get; }
        public string DocumentType { get; }
        public string DocumentNumber { get; }

        public BookingPersonInfo(string fullName, string phoneNumber, string documentType, string documentNumber)
        {
            FullName = fullName;
            PhoneNumber = phoneNumber;
            DocumentType = documentType;
            DocumentNumber = documentNumber;
        }
    }

    public sealed class RoomOccupantInfo
    {
        public string FullName { get; }
        public string? DocumentType { get; }
        public string? DocumentNumber { get; }

        public RoomOccupantInfo(string fullName, string? documentType, string? documentNumber)
        {
            FullName = fullName;
            DocumentType = documentType;
            DocumentNumber = documentNumber;
        }
    }

    public sealed class RoomOccupantGroupInfo
    {
        public AvailableRoomInfo Room { get; }
        public IReadOnlyList<RoomOccupantInfo> Occupants { get; }

        public RoomOccupantGroupInfo(AvailableRoomInfo room, IReadOnlyList<RoomOccupantInfo> occupants)
        {
            Room = room;
            Occupants = occupants;
        }
    }

    public sealed class GuestInformationConfirmedEventArgs : EventArgs
    {
        public BookingPersonInfo BookingPerson { get; }
        public IReadOnlyList<RoomOccupantGroupInfo> RoomOccupants { get; }

        public GuestInformationConfirmedEventArgs(
            BookingPersonInfo bookingPerson,
            IReadOnlyList<RoomOccupantGroupInfo> roomOccupants)
        {
            BookingPerson = bookingPerson;
            RoomOccupants = roomOccupants;
        }
    }

    // Màn hình 03 – Thông tin khách lưu trú.
    // Được nhúng vào FormDatPhongTrucTiep bằng UserControl, không mở cửa sổ mới.
    public sealed class FormThongTinKhach : UserControl
    {
        private readonly Color _navy = ColorTranslator.FromHtml("#183653");
        private readonly Color _navyDark = ColorTranslator.FromHtml("#142B45");
        private readonly Color _navyMuted = ColorTranslator.FromHtml("#687A91");
        private readonly Color _border = ColorTranslator.FromHtml("#D9E3EF");
        private readonly Color _page = ColorTranslator.FromHtml("#F4F7FB");
        private readonly Color _paleBlue = ColorTranslator.FromHtml("#E8EEF6");
        private readonly Color _danger = ColorTranslator.FromHtml("#C94B4B");
        private const string FontName = "Segoe UI";

        private readonly RoomSearchRequest _request;
        private readonly List<AvailableRoomInfo> _selectedRooms;
        private readonly List<RoomGuestGroupControls> _roomGroups = new();

        private Image? _logoImage;
        private Image? _bannerImage;
        private readonly Dictionary<string, Image?> _roomImages = new(StringComparer.OrdinalIgnoreCase);

        private TextBox _bookingNameInput = null!;
        private TextBox _bookingPhoneInput = null!;
        private ComboBox _bookingDocumentTypeInput = null!;
        private TextBox _bookingDocumentNumberInput = null!;
        private Label _bookingDocumentNumberLabel = null!;
        private Panel _roomGroupsHost = null!;
        private PictureBox _summaryRoomImage = null!;
        private Label _summaryMode = null!;
        private Label _summaryRoomType = null!;
        private Label _summaryRoomNumbers = null!;
        private Label _summaryCheckIn = null!;
        private Label _summaryCheckOut = null!;
        private Label _summaryDuration = null!;
        private Label _summaryOccupantCount = null!;
        private Button _continueButton = null!;

        public event EventHandler? BackRequested;
        public event EventHandler<GuestInformationConfirmedEventArgs>? ContinueRequested;

        public FormThongTinKhach(
            RoomSearchRequest request,
            IEnumerable<AvailableRoomInfo> selectedRooms)
        {
            _request = request ?? throw new ArgumentNullException(nameof(request));
            _selectedRooms = (selectedRooms ?? throw new ArgumentNullException(nameof(selectedRooms))).ToList();

            Dock = DockStyle.Fill;
            BackColor = _page;
            Font = new Font(FontName, 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            LoadAssets();
            BuildInterface();
            UpdateSummary();
        }

        private void LoadAssets()
        {
            _logoImage = LoadAsset("logoca.jpg");
            _bannerImage = LoadAsset("sanhkhachsan.jpg");
            _roomImages["Phòng thường"] = LoadAsset("phongkhachsan1.jpg");
            _roomImages["Phòng đôi"] = LoadAsset("phongkhachsan2.jpg");
            _roomImages["Phòng tầm trung"] = LoadAsset("phongkhachsan3.jpg");
            _roomImages["Phòng VIP"] = LoadAsset("phongkhachsan.jpg");
        }

        private Image? LoadAsset(string fileName)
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
                catch
                {
                    // Tiếp tục thử đường dẫn khác nếu ảnh không đọc được.
                }
            }

            return null;
        }

        private void BuildInterface()
        {
            var root = new TableLayoutPanel
            {
                Name = "pnlThongTinKhachRoot",
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = _page,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildProgress(), 0, 1);
            root.Controls.Add(BuildMainContent(), 0, 2);
            root.Controls.Add(BuildFooter(), 0, 3);
            Controls.Add(root);
        }

        private Control BuildHeader()
        {
            var header = new Panel
            {
                Name = "pnlHeaderThongTinKhach",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(28, 8, 28, 8)
            };

            header.Paint += (_, e) =>
            {
                e.Graphics.Clear(Color.White);
                if (_bannerImage != null && header.Width > 520)
                {
                    Rectangle bannerBounds = new Rectangle(390, 0, Math.Max(1, header.Width - 650), header.Height);
                    DrawImageCover(e.Graphics, _bannerImage, bannerBounds, 0.78F);

                    Rectangle leftFadeBounds = new Rectangle(345, 0, 330, header.Height);
                    using var leftFade = new LinearGradientBrush(
                        leftFadeBounds,
                        Color.White,
                        Color.FromArgb(0, Color.White),
                        LinearGradientMode.Horizontal);
                    e.Graphics.FillRectangle(leftFade, leftFadeBounds);

                    Rectangle rightFadeBounds = new Rectangle(Math.Max(390, header.Width - 470), 0, 470, header.Height);
                    using var rightFade = new LinearGradientBrush(
                        rightFadeBounds,
                        Color.FromArgb(0, Color.White),
                        Color.FromArgb(225, Color.White),
                        LinearGradientMode.Horizontal);
                    e.Graphics.FillRectangle(rightFade, rightFadeBounds);
                }
            };

            var logo = new PictureBox
            {
                Name = "picLogoThongTinKhach",
                Size = new Size(80, 84),
                Location = new Point(18, 9),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Image = _logoImage
            };

            var brand = MakeLabel("CANARIA HOTEL", 27F, _navy, false);
            brand.Font = new Font("Palatino Linotype", 27F, FontStyle.Regular);
            brand.Location = new Point(112, 16);
            brand.Size = new Size(300, 42);

            var subBrand = MakeLabel("B O U T I Q U E   H O T E L", 8.5F, _navyMuted, false);
            subBrand.Location = new Point(117, 60);
            subBrand.Size = new Size(260, 20);

            var divider = new Panel
            {
                BackColor = _navyMuted,
                Size = new Size(1, 70),
                Location = new Point(430, 14)
            };

            var slogan = MakeLabel("Trải nghiệm lưu trú\ntrọn vẹn hơn", 16F, _navy, false);
            slogan.Font = new Font("Palatino Linotype", 16F, FontStyle.Italic);
            slogan.TextAlign = ContentAlignment.MiddleCenter;
            slogan.Size = new Size(260, 72);
            slogan.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            slogan.Location = new Point(Math.Max(450, header.ClientSize.Width - 290), 10);
            header.Resize += (_, _) => slogan.Left = Math.Max(450, header.ClientSize.Width - 290);

            header.Controls.Add(logo);
            header.Controls.Add(brand);
            header.Controls.Add(subBrand);
            header.Controls.Add(divider);
            header.Controls.Add(slogan);
            return header;
        }

        private Control BuildProgress()
        {
            var host = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(34, 4, 34, 4)
            };

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 7,
                RowCount = 1,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1.33F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1.33F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1.33F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));

            grid.Controls.Add(CreateProgressStep(1, "Hình thức thuê & nhu cầu phòng", 1), 0, 0);
            grid.Controls.Add(CreateProgressConnector(), 1, 0);
            grid.Controls.Add(CreateProgressStep(2, "Chọn phòng", 1), 2, 0);
            grid.Controls.Add(CreateProgressConnector(), 3, 0);
            grid.Controls.Add(CreateProgressStep(3, "Thông tin khách lưu trú", 2), 4, 0);
            grid.Controls.Add(CreateProgressConnector(), 5, 0);
            grid.Controls.Add(CreateProgressStep(4, "Xác nhận & thanh toán", 0), 6, 0);

            host.Controls.Add(grid);
            return host;
        }

        private Control CreateProgressConnector()
        {
            var connector = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            connector.Paint += (_, e) =>
            {
                using var pen = new Pen(_border, 1.25F);
                int y = connector.ClientSize.Height / 2;
                e.Graphics.DrawLine(pen, 1, y, Math.Max(1, connector.ClientSize.Width - 1), y);
            };
            return connector;
        }

        // state: 0 = chưa tới, 1 = hoàn tất, 2 = đang thực hiện.
        private Control CreateProgressStep(int number, string title, int state)
        {
            var cell = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = Padding.Empty };
            var circle = new Panel
            {
                Size = new Size(38, 38),
                Location = new Point(4, 12),
                BackColor = state == 0 ? _paleBlue : _navy
            };

            var numberLabel = MakeLabel(state == 1 ? "✓" : number.ToString(), 14F,
                state == 0 ? _navy : Color.White, true);
            numberLabel.Dock = DockStyle.Fill;
            numberLabel.TextAlign = ContentAlignment.MiddleCenter;
            circle.Controls.Add(numberLabel);

            var titleLabel = MakeLabel(title, 10.2F, state == 2 ? _navy : _navyMuted, state == 2);
            titleLabel.Location = new Point(50, 8);
            titleLabel.Size = new Size(205, 46);
            titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            titleLabel.AutoEllipsis = true;
            cell.Controls.Add(circle);
            cell.Controls.Add(titleLabel);

            if (state == 2)
            {
                var underline = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 3,
                    BackColor = _navy
                };
                cell.Controls.Add(underline);
            }
            return cell;
        }

        private Control BuildMainContent()
        {
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = _page,
                Padding = new Padding(28, 12, 28, 8),
                Margin = Padding.Empty
            };
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 66F));

            body.Controls.Add(BuildPageHeading(), 0, 0);
            body.Controls.Add(BuildThreeColumns(), 0, 1);
            body.Controls.Add(BuildBottomActions(), 0, 2);
            return body;
        }

        private Control BuildPageHeading()
        {
            var host = new Panel { Dock = DockStyle.Fill, BackColor = _page };

            var icon = MakeLabel("▣", 27F, _navy, true);
            icon.Location = new Point(2, 1);
            icon.Size = new Size(52, 40);
            icon.TextAlign = ContentAlignment.MiddleLeft;

            var title = MakeLabel("Thông tin khách lưu trú", 22F, _navy, true);
            title.Font = new Font("Palatino Linotype", 22F, FontStyle.Bold);
            title.Location = new Point(62, 0);
            title.Size = new Size(540, 40);

            var subtitle = MakeLabel("(*)  Các trường bắt buộc phải nhập", 10.8F, _navyMuted, false);
            subtitle.Location = new Point(63, 39);
            subtitle.Size = new Size(480, 24);
            subtitle.Text = "(*)  Các trường bắt buộc phải nhập";

            host.Controls.Add(icon);
            host.Controls.Add(title);
            host.Controls.Add(subtitle);
            return host;
        }

        private Control BuildThreeColumns()
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = _page,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29F));

            var bookingCard = BuildBookingPersonCard();
            bookingCard.Margin = new Padding(0, 0, 12, 0);
            var occupantsCard = BuildOccupantsCard();
            occupantsCard.Margin = new Padding(0, 0, 12, 0);
            var summaryCard = BuildSummaryCard();
            summaryCard.Margin = new Padding(0);

            grid.Controls.Add(bookingCard, 0, 0);
            grid.Controls.Add(occupantsCard, 1, 0);
            grid.Controls.Add(summaryCard, 2, 0);
            return grid;
        }

        private Panel BuildBookingPersonCard()
        {
            var card = CreateBorderCard("pnlThongTinNguoiDat");

            var header = CreateSectionHeader("●   THÔNG TIN NGƯỜI ĐẶT");
            header.Dock = DockStyle.Fill;
            header.Height = 48;

            var content = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(16, 14, 16, 10)
            };

            var cardLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            cardLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));

            var fields = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66F));
            for (int i = 0; i < 4; i++)
                fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));

            fields.Controls.Add(MakeRequiredLabel("Họ và tên"), 0, 0);
            _bookingNameInput = MakeTextBox("Nhập họ và tên đầy đủ", 100);
            fields.Controls.Add(_bookingNameInput, 1, 0);

            fields.Controls.Add(MakeRequiredLabel("Số điện thoại"), 0, 1);
            _bookingPhoneInput = MakeTextBox("Nhập số điện thoại (bắt đầu bằng 0)", 10);
            _bookingPhoneInput.MaxLength = 10;
            fields.Controls.Add(_bookingPhoneInput, 1, 1);

            fields.Controls.Add(MakeRequiredLabel("Loại giấy tờ"), 0, 2);
            _bookingDocumentTypeInput = MakeComboBox(new[] { "CCCD", "Hộ chiếu" });
            _bookingDocumentTypeInput.SelectedIndex = 0;
            _bookingDocumentTypeInput.SelectedIndexChanged += (_, _) => UpdateBookingDocumentLabel();
            fields.Controls.Add(_bookingDocumentTypeInput, 1, 2);

            _bookingDocumentNumberLabel = MakeRequiredLabel("Số CCCD");
            fields.Controls.Add(_bookingDocumentNumberLabel, 0, 3);
            _bookingDocumentNumberInput = MakeTextBox("Nhập số CCCD gồm 12 chữ số", 12);
            fields.Controls.Add(_bookingDocumentNumberInput, 1, 3);

            var note = CreateInfoNote(
                "ⓘ  Người đặt là đầu mối liên hệ. Nếu người đặt cũng lưu trú, hãy thêm họ vào danh sách khách của phòng.",
                50);
            note.Dock = DockStyle.Fill;
            note.Margin = Padding.Empty;

            cardLayout.Controls.Add(fields, 0, 0);
            cardLayout.Controls.Add(note, 0, 1);
            content.Controls.Add(cardLayout);

            var outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            outer.Controls.Add(header, 0, 0);
            outer.Controls.Add(content, 0, 1);

            card.Controls.Add(outer);
            return card;
        }

        private void UpdateBookingDocumentLabel()
        {
            bool isPassport = string.Equals(_bookingDocumentTypeInput.SelectedItem?.ToString(), "Hộ chiếu", StringComparison.OrdinalIgnoreCase);
            _bookingDocumentNumberLabel.Text = isPassport ? "Số hộ chiếu *" : "Số CCCD *";
            _bookingDocumentNumberInput.MaxLength = isPassport ? 12 : 12;
            _bookingDocumentNumberInput.Text = string.Empty;
            _bookingDocumentNumberInput.PlaceholderText = isPassport
                ? "Nhập 6–12 ký tự chữ và số"
                : "Nhập số CCCD gồm 12 chữ số";
        }

        private Panel BuildOccupantsCard()
        {
            var card = CreateBorderCard("pnlDanhSachKhachLuuTru");

            var header = CreateSectionHeader("●●   DANH SÁCH KHÁCH THỰC TẾ LƯU TRÚ");
            header.Dock = DockStyle.Fill;
            header.Height = 48;

            _roomGroupsHost = new Panel
            {
                Name = "pnlDanhSachKhachTheoPhong",
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.White,
                Padding = Padding.Empty,
                Margin = Padding.Empty
            };

            var outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            outer.Controls.Add(header, 0, 0);
            outer.Controls.Add(_roomGroupsHost, 0, 1);
            card.Controls.Add(outer);

            if (_selectedRooms.Count == 0)
            {
                var emptyState = CreateInfoNote(
                    "Chưa nhận được danh sách phòng đã chọn. Vui lòng quay lại bước chọn phòng và xác nhận ít nhất một phòng.",
                    70);
                emptyState.Location = new Point(12, 12);
                emptyState.Size = new Size(Math.Max(280, _roomGroupsHost.ClientSize.Width - 24), 70);
                _roomGroupsHost.Controls.Add(emptyState);
                return card;
            }

            foreach (AvailableRoomInfo room in _selectedRooms)
            {
                RoomGuestGroupControls group = CreateRoomGuestGroup(room);
                _roomGroups.Add(group);
                _roomGroupsHost.Controls.Add(group.Container);
            }

            _roomGroupsHost.Resize += (_, _) => LayoutRoomGroups();
            _roomGroupsHost.HandleCreated += (_, _) => LayoutRoomGroups();
            _roomGroupsHost.VisibleChanged += (_, _) =>
            {
                if (_roomGroupsHost.Visible)
                    LayoutRoomGroups();
            };
            LayoutRoomGroups();

            return card;
        }

        private RoomGuestGroupControls CreateRoomGuestGroup(AvailableRoomInfo room)
        {
            var container = new Panel
            {
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            var roomHeader = new Label
            {
                Text = "▰   PHÒNG " + room.RoomNumber + "   ·   " + room.RoomType.ToUpperInvariant(),
                Font = new Font(FontName, 10.5F, FontStyle.Bold),
                ForeColor = _navy,
                BackColor = _paleBlue,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true
            };

            var guidance = MakeLabel(
                "Nhập người thực tế ở phòng này. Nếu người đặt cũng lưu trú, bấm “Dùng thông tin người đặt”.",
                9.1F,
                _navyMuted,
                false);
            guidance.TextAlign = ContentAlignment.MiddleLeft;

            var rowsHost = new Panel
            {
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            var note = CreateInfoNote(
                "ⓘ  Giấy tờ khách đi cùng không bắt buộc. Nếu nhập, cần điền cả loại và số giấy tờ.",
                40);

            var addButton = MakeButton("＋   Thêm khách đi cùng", false);
            addButton.Height = 38;
            var group = new RoomGuestGroupControls(
                room,
                container,
                roomHeader,
                guidance,
                rowsHost,
                note);

            addButton.Click += (_, _) => AddGuestRow(group);
            group.AddButton = addButton;

            container.Controls.Add(roomHeader);
            container.Controls.Add(guidance);
            container.Controls.Add(rowsHost);
            container.Controls.Add(note);
            container.Controls.Add(addButton);

            // Mỗi phòng luôn có sẵn một dòng nhập người lưu trú.
            AddGuestRow(group);

            return group;
        }

        private void AddGuestRow(RoomGuestGroupControls group)
        {
            int index = group.Guests.Count + 1;

            var row = new GuestRowControls
            {
                NameInput = MakeTextBox("Nhập họ và tên khách lưu trú", 100),
                DocumentTypeInput = MakeComboBox(new[] { "Không cung cấp", "CCCD", "Hộ chiếu" }),
                DocumentNumberInput = MakeTextBox("Nhập số giấy tờ (nếu có)", 12)
            };
            row.DocumentTypeInput.SelectedIndex = 0;
            row.NameInput.Margin = new Padding(3, 3, 3, 3);
            row.DocumentTypeInput.Margin = new Padding(3, 3, 3, 3);
            row.DocumentNumberInput.Margin = new Padding(3, 3, 3, 3);

            var guestCard = new Panel
            {
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = Padding.Empty,
                Padding = new Padding(7)
            };

            var heading = new Panel
            {
                BackColor = Color.White,
                Margin = Padding.Empty
            };

            var guestTitle = MakeLabel(
                index == 1 ? "Khách lưu trú 1 · Khách chính" : "Khách đi cùng " + index,
                9.8F,
                _navy,
                true);
            guestTitle.TextAlign = ContentAlignment.MiddleLeft;

            heading.Controls.Add(guestTitle);
            row.TitleLabel = guestTitle;

            if (index == 1)
            {
                var copyBookingButton = MakeSmallTextButton("Dùng thông tin người đặt");
                copyBookingButton.ForeColor = _navy;
                copyBookingButton.Size = new Size(122, 24);
                copyBookingButton.Click += (_, _) => CopyBookingPersonToGuest(row);
                heading.Controls.Add(copyBookingButton);
                row.ActionButton = copyBookingButton;
            }
            else
            {
                var removeButton = MakeSmallTextButton("Xóa");
                removeButton.ForeColor = _danger;
                removeButton.Size = new Size(58, 24);
                removeButton.Click += (_, _) => RemoveGuestRow(group, row);
                heading.Controls.Add(removeButton);
                row.ActionButton = removeButton;
            }

            var fields = new TableLayoutPanel
            {
                BackColor = Color.White,
                ColumnCount = 2,
                RowCount = 3,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66F));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));

            fields.Controls.Add(MakeRequiredLabel("Họ và tên"), 0, 0);
            fields.Controls.Add(row.NameInput, 1, 0);
            fields.Controls.Add(MakeLabel("Loại giấy tờ (nếu có)", 8.8F, _navyMuted, false), 0, 1);
            fields.Controls.Add(row.DocumentTypeInput, 1, 1);
            fields.Controls.Add(MakeLabel("Số giấy tờ (nếu có)", 8.8F, _navyMuted, false), 0, 2);
            fields.Controls.Add(row.DocumentNumberInput, 1, 2);

            guestCard.Controls.Add(heading);
            guestCard.Controls.Add(fields);

            row.Card = guestCard;
            row.Heading = heading;
            row.Fields = fields;
            group.Guests.Add(row);
            group.GuestRowsHost.Controls.Add(guestCard);

            row.NameInput.TextChanged += (_, _) => UpdateSummary();
            UpdateGuestGroupLayout(group);
        }

        private void CopyBookingPersonToGuest(GuestRowControls guest)
        {
            string fullName = _bookingNameInput.Text.Trim();
            if (string.IsNullOrWhiteSpace(fullName))
            {
                ShowValidation("Vui lòng nhập họ tên người đặt trước khi sao chép.", _bookingNameInput);
                return;
            }

            guest.NameInput.Text = fullName;

            string documentType = _bookingDocumentTypeInput.SelectedItem?.ToString() ?? "CCCD";
            guest.DocumentTypeInput.SelectedItem = documentType;
            guest.DocumentNumberInput.Text = _bookingDocumentNumberInput.Text.Trim();

            guest.NameInput.Focus();
        }

        private void RemoveGuestRow(RoomGuestGroupControls group, GuestRowControls row)
        {
            if (group.Guests.Count <= 1)
            {
                MessageBox.Show(
                    "Mỗi phòng cần ít nhất một khách lưu trú. Bạn không thể xóa dòng cuối cùng.",
                    "Không thể xóa",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            group.Guests.Remove(row);
            group.GuestRowsHost.Controls.Remove(row.Card);
            row.Card.Dispose();

            RenumberGuestRows(group);
            UpdateGuestGroupLayout(group);
            UpdateSummary();
        }

        private void RenumberGuestRows(RoomGuestGroupControls group)
        {
            for (int i = 0; i < group.Guests.Count; i++)
            {
                GuestRowControls row = group.Guests[i];
                row.TitleLabel.Text = i == 0
                    ? "Khách lưu trú 1 · Khách chính"
                    : "Khách đi cùng " + (i + 1);

            }
        }

        private void UpdateGuestGroupLayout(RoomGuestGroupControls group)
        {
            LayoutRoomGroups();
        }

        private void LayoutRoomGroups()
        {
            if (_roomGroupsHost == null || _roomGroupsHost.IsDisposed)
                return;

            int availableWidth = _roomGroupsHost.ClientSize.Width;
            if (availableWidth <= 0)
                return;

            int groupWidth = Math.Max(300, availableWidth - 26);
            int top = 12;

            foreach (RoomGuestGroupControls group in _roomGroups)
            {
                group.Container.Width = groupWidth;

                group.RoomHeader.SetBounds(10, 8, groupWidth - 20, 32);
                group.Guidance.SetBounds(12, 44, groupWidth - 24, 24);

                int rowWidth = groupWidth - 24;
                int rowHeight = 148;
                int rowsHeight = group.Guests.Count * 154;

                group.GuestRowsHost.SetBounds(12, 72, rowWidth, rowsHeight);

                for (int i = 0; i < group.Guests.Count; i++)
                {
                    GuestRowControls row = group.Guests[i];
                    row.Card.SetBounds(0, i * 154, rowWidth - 2, rowHeight);
                    row.Heading.SetBounds(7, 5, row.Card.ClientSize.Width - 14, 26);
                    row.TitleLabel.SetBounds(0, 0, Math.Max(150, row.Heading.ClientSize.Width - 125), 26);
                    int actionWidth = row.ActionButton.Text == "Dùng thông tin người đặt" ? 122 : 58;
                    row.ActionButton.SetBounds(
                        Math.Max(0, row.Heading.ClientSize.Width - actionWidth),
                        1,
                        actionWidth,
                        24);
                    row.Fields.SetBounds(7, 34, row.Card.ClientSize.Width - 14, 105);
                    row.Fields.PerformLayout();
                }

                int noteY = 72 + rowsHeight + 8;
                group.Note.SetBounds(12, noteY, rowWidth, 42);

                int buttonY = noteY + 49;
                int buttonWidth = Math.Min(250, rowWidth);
                group.AddButton.SetBounds(
                    12 + (rowWidth - buttonWidth) / 2,
                    buttonY,
                    buttonWidth,
                    36);

                group.Container.Height = buttonY + 48;
                group.Container.SetBounds(12, top, groupWidth, group.Container.Height);
                top += group.Container.Height + 14;
            }

            _roomGroupsHost.AutoScrollMinSize = new Size(0, top + 6);
        }

        private Control BuildSummaryCard()
        {
            var card = CreateBorderCard("pnlTomTatDatPhong");
            var header = CreateSectionHeader("TÓM TẮT ĐẶT PHÒNG");
            header.Dock = DockStyle.Top;
            header.Height = 44;

            var content = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10)
            };

            var imageHost = new Panel
            {
                Dock = DockStyle.Top,
                Height = 172,
                BackColor = _paleBlue,
                Margin = new Padding(0, 0, 0, 7)
            };
            _summaryRoomImage = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = _paleBlue
            };
            imageHost.Controls.Add(_summaryRoomImage);

            var rows = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            for (int i = 0; i < 7; i++)
                rows.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / 7F));

            _summaryMode = AddSummaryRow(rows, 0, "◷", "Hình thức thuê", "");
            _summaryRoomType = AddSummaryRow(rows, 1, "▰", "Loại phòng", "");
            _summaryRoomNumbers = AddSummaryRow(rows, 2, "▣", "Phòng đã chọn", "");
            _summaryCheckIn = AddSummaryRow(rows, 3, "▦", "Nhận phòng", "");
            _summaryCheckOut = AddSummaryRow(rows, 4, "⌛", "Dự kiến trả", "");
            _summaryDuration = AddSummaryRow(rows, 5, "◴", "Thời lượng", "");
            _summaryOccupantCount = AddSummaryRow(rows, 6, "♙", "Số khách lưu trú", "");

            var note = CreateInfoNote("Thông tin khách và phòng đã chọn sẽ được kiểm tra trước khi tiếp tục.", 54);
            note.Dock = DockStyle.Bottom;
            note.Margin = new Padding(0, 6, 0, 0);

            content.Controls.Add(rows);
            content.Controls.Add(note);
            content.Controls.Add(imageHost);
            card.Controls.Add(content);
            card.Controls.Add(header);
            header.BringToFront();
            return card;
        }

        private Label AddSummaryRow(TableLayoutPanel host, int rowIndex, string icon, string title, string value)
        {
            var row = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = Padding.Empty
            };
            var iconLabel = MakeLabel(icon, 16F, _navy, true);
            iconLabel.Location = new Point(3, 0);
            iconLabel.Size = new Size(29, 40);
            iconLabel.TextAlign = ContentAlignment.MiddleCenter;

            var nameLabel = MakeLabel(title, 9.4F, _navyMuted, false);
            nameLabel.Location = new Point(34, 0);
            nameLabel.Size = new Size(112, 40);
            nameLabel.TextAlign = ContentAlignment.MiddleLeft;

            var valueLabel = MakeLabel(value, 9.4F, _navy, true);
            valueLabel.Dock = DockStyle.Right;
            valueLabel.Width = 142;
            valueLabel.TextAlign = ContentAlignment.MiddleRight;
            valueLabel.AutoEllipsis = true;

            var line = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = _border };
            row.Controls.Add(iconLabel);
            row.Controls.Add(nameLabel);
            row.Controls.Add(valueLabel);
            row.Controls.Add(line);
            host.Controls.Add(row, 0, rowIndex);
            return valueLabel;
        }

        private Control BuildBottomActions()
        {
            var actions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _page,
                Margin = Padding.Empty,
                Padding = new Padding(0, 7, 0, 0)
            };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));

            var backHost = new Panel { Dock = DockStyle.Fill, BackColor = _page };
            var back = MakeButton("‹   Quay lại", false);
            back.Name = "btnQuayLaiThongTinKhach";
            back.Size = new Size(220, 50);
            back.Location = new Point(0, 0);
            back.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            back.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
            backHost.Controls.Add(back);

            var nextHost = new Panel { Dock = DockStyle.Fill, BackColor = _page };
            _continueButton = MakeButton("Tiếp tục   →", true);
            _continueButton.Name = "btnTiepTucThongTinKhach";
            _continueButton.Size = new Size(440, 52);
            _continueButton.Location = new Point(0, 0);
            _continueButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _continueButton.Click += (_, _) => ValidateAndContinue();
            nextHost.Controls.Add(_continueButton);
            nextHost.Resize += (_, _) =>
            {
                int width = Math.Min(440, Math.Max(260, nextHost.ClientSize.Width - 4));
                _continueButton.Width = width;
                _continueButton.Left = Math.Max(0, nextHost.ClientSize.Width - width);
            };

            actions.Controls.Add(backHost, 0, 0);
            actions.Controls.Add(nextHost, 1, 0);
            return actions;
        }

        private Control BuildFooter()
        {
            var footer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _page,
                Padding = new Padding(26, 0, 26, 0)
            };

            var line = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _border };
            var note = MakeLabel("Bạn cần giúp đỡ? Vui lòng liên hệ quầy lễ tân nhé.", 11.8F, _navy, false);
            note.Font = new Font("Palatino Linotype", 12F, FontStyle.Italic);
            note.Dock = DockStyle.Fill;
            note.TextAlign = ContentAlignment.MiddleCenter;

            footer.Controls.Add(note);
            footer.Controls.Add(line);
            return footer;
        }

        private void ValidateAndContinue()
        {
            string bookingName = _bookingNameInput.Text.Trim();
            string phone = _bookingPhoneInput.Text.Trim();
            string documentType = _bookingDocumentTypeInput.SelectedItem?.ToString() ?? "CCCD";
            string documentNumber = _bookingDocumentNumberInput.Text.Trim();

            if (!ValidateName(bookingName, "người đặt"))
            {
                _bookingNameInput.Focus();
                return;
            }

            if (!Regex.IsMatch(phone, @"^0\d{9}$"))
            {
                ShowValidation("Số điện thoại phải gồm đúng 10 chữ số và bắt đầu bằng 0.", _bookingPhoneInput);
                return;
            }

            if (!ValidateDocument(documentType, documentNumber, "người đặt"))
            {
                _bookingDocumentNumberInput.Focus();
                return;
            }

            if (_roomGroups.Count == 0)
            {
                MessageBox.Show(
                    "Chưa có phòng được chọn. Vui lòng quay lại bước chọn phòng.",
                    "Thiếu phòng lưu trú",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var bookingPerson = new BookingPersonInfo(bookingName, phone, documentType, documentNumber);
            var groups = new List<RoomOccupantGroupInfo>();

            foreach (RoomGuestGroupControls group in _roomGroups)
            {
                var occupants = new List<RoomOccupantInfo>();
                foreach (GuestRowControls guest in group.Guests)
                {
                    string guestName = guest.NameInput.Text.Trim();
                    string? guestDocumentType = guest.DocumentTypeInput.SelectedIndex <= 0
                        ? null
                        : guest.DocumentTypeInput.SelectedItem?.ToString();
                    string guestDocumentNumber = guest.DocumentNumberInput.Text.Trim();

                    if (!ValidateName(guestName, "khách lưu trú phòng " + group.Room.RoomNumber))
                    {
                        guest.NameInput.Focus();
                        return;
                    }

                    bool hasType = !string.IsNullOrWhiteSpace(guestDocumentType);
                    bool hasNumber = !string.IsNullOrWhiteSpace(guestDocumentNumber);
                    if (hasType != hasNumber)
                    {
                        ShowValidation(
                            "Với khách đi cùng, nếu nhập giấy tờ thì cần nhập cả loại và số giấy tờ.",
                            hasType ? guest.DocumentNumberInput : guest.DocumentTypeInput);
                        return;
                    }

                    if (hasType && !ValidateDocument(guestDocumentType!, guestDocumentNumber, "khách lưu trú"))
                    {
                        guest.DocumentNumberInput.Focus();
                        return;
                    }

                    occupants.Add(new RoomOccupantInfo(guestName, guestDocumentType, hasNumber ? guestDocumentNumber : null));
                }

                groups.Add(new RoomOccupantGroupInfo(group.Room, occupants));
            }

            ContinueRequested?.Invoke(this, new GuestInformationConfirmedEventArgs(bookingPerson, groups));
        }

        private bool ValidateName(string value, string personDescription)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                MessageBox.Show("Vui lòng nhập họ và tên " + personDescription + ".", "Thiếu thông tin bắt buộc",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (value.Length > 100)
            {
                MessageBox.Show("Họ và tên không được vượt quá 100 ký tự.", "Thông tin không hợp lệ",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private bool ValidateDocument(string type, string number, string personDescription)
        {
            if (string.Equals(type, "CCCD", StringComparison.OrdinalIgnoreCase))
            {
                if (!Regex.IsMatch(number, @"^\d{12}$"))
                {
                    MessageBox.Show("Số CCCD của " + personDescription + " phải gồm đúng 12 chữ số.",
                        "Số CCCD không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                return true;
            }

            if (string.Equals(type, "Hộ chiếu", StringComparison.OrdinalIgnoreCase))
            {
                if (!Regex.IsMatch(number, @"^[A-Za-z0-9]{6,12}$"))
                {
                    MessageBox.Show("Số hộ chiếu phải gồm từ 6 đến 12 ký tự chữ và số.",
                        "Số hộ chiếu không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                return true;
            }

            MessageBox.Show("Vui lòng chọn loại giấy tờ hợp lệ.", "Thiếu loại giấy tờ",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private void ShowValidation(string message, Control control)
        {
            MessageBox.Show(message, "Thông tin chưa hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            control.Focus();
        }

        private void UpdateSummary()
        {
            _summaryMode.Text = _request.IsHourly ? "Theo giờ" : "Theo ngày";
            _summaryRoomType.Text = _selectedRooms.Count == 0
                ? "Chưa có phòng"
                : string.Join(", ", _selectedRooms.Select(x => x.RoomType).Distinct(StringComparer.OrdinalIgnoreCase));
            _summaryRoomNumbers.Text = _selectedRooms.Count == 0
                ? "Chưa chọn"
                : string.Join(", ", _selectedRooms.Select(x => x.RoomNumber));
            _summaryCheckIn.Text = _request.CheckIn.ToString("HH:mm, dd/MM/yyyy");
            _summaryCheckOut.Text = _request.ExpectedCheckOut.ToString("HH:mm, dd/MM/yyyy");
            _summaryDuration.Text = GetDurationText();
            int namedOccupants = _roomGroups
                .SelectMany(x => x.Guests)
                .Count(x => !string.IsNullOrWhiteSpace(x.NameInput.Text));
            _summaryOccupantCount.Text = namedOccupants == 0
                ? "Chưa nhập"
                : namedOccupants + " khách";

            if (_selectedRooms.Count > 0)
            {
                string firstRoomType = _selectedRooms[0].RoomType;
                if (_roomImages.TryGetValue(firstRoomType, out Image? image))
                    _summaryRoomImage.Image = image;
            }
        }

        private string GetDurationText()
        {
            if (_request.IsHourly)
                return _request.DurationHours + " giờ";

            int nights = Math.Max(1, (_request.ExpectedCheckOut.Date - _request.CheckIn.Date).Days);
            return nights + " đêm";
        }

        private Panel CreateBorderCard(string name)
        {
            var panel = new Panel
            {
                Name = name,
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = Padding.Empty
            };
            return panel;
        }

        private Panel CreateSectionHeader(string title)
        {
            var header = new Panel
            {
                BackColor = _navyDark,
                Padding = new Padding(14, 0, 10, 0),
                Height = 46
            };
            var label = MakeLabel(title, 12F, Color.White, true);
            label.Dock = DockStyle.Fill;
            label.Font = new Font("Palatino Linotype", 13F, FontStyle.Bold);
            label.TextAlign = ContentAlignment.MiddleLeft;
            header.Controls.Add(label);
            return header;
        }

        private Label MakeRequiredLabel(string text)
        {
            var label = MakeLabel(text + " *", 10.2F, _navy, true);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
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
                AutoEllipsis = true
            };
        }

        private TextBox MakeTextBox(string placeholder, int maxLength)
        {
            return new TextBox
            {
                Font = new Font(FontName, 10.3F, FontStyle.Regular),
                ForeColor = _navy,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Dock = DockStyle.Fill,
                MaxLength = maxLength,
                PlaceholderText = placeholder,
                Margin = new Padding(3, 7, 3, 7)
            };
        }

        private ComboBox MakeComboBox(IEnumerable<string> items)
        {
            var combo = new ComboBox
            {
                Font = new Font(FontName, 10.3F, FontStyle.Regular),
                ForeColor = _navy,
                BackColor = Color.White,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(3, 7, 3, 7)
            };
            foreach (string item in items)
                combo.Items.Add(item);
            return combo;
        }

        private Panel CreateInfoNote(string text, int height)
        {
            var note = new Panel
            {
                Height = height,
                BackColor = _paleBlue,
                Padding = new Padding(10, 4, 10, 4)
            };
            var label = MakeLabel(text, 9.0F, _navy, false);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            note.Controls.Add(label);
            return note;
        }

        private Button MakeButton(string text, bool primary)
        {
            var button = new Button
            {
                Text = text,
                Font = primary
                    ? new Font("Palatino Linotype", 15F, FontStyle.Bold)
                    : new Font("Palatino Linotype", 14.5F, FontStyle.Bold),
                BackColor = primary ? _navy : Color.White,
                ForeColor = primary ? Color.White : _navy,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleCenter
            };
            button.FlatAppearance.BorderColor = _navy;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.MouseOverBackColor = primary
                ? ColorTranslator.FromHtml("#244765")
                : ColorTranslator.FromHtml("#EDF2F8");
            button.FlatAppearance.MouseDownBackColor = ColorTranslator.FromHtml("#DCE5EF");
            return button;
        }

        private Button MakeSmallTextButton(string text)
        {
            var button = new Button
            {
                Text = text,
                Font = new Font(FontName, 8.5F, FontStyle.Regular),
                BackColor = Color.White,
                ForeColor = _danger,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = Padding.Empty
            };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        private static void DrawImageCover(Graphics graphics, Image image, Rectangle bounds, float opacity)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;

            float targetRatio = bounds.Width / (float)bounds.Height;
            float sourceRatio = image.Width / (float)image.Height;
            Rectangle source;
            if (sourceRatio > targetRatio)
            {
                int sourceWidth = Math.Max(1, (int)Math.Round(image.Height * targetRatio));
                source = new Rectangle((image.Width - sourceWidth) / 2, 0, sourceWidth, image.Height);
            }
            else
            {
                int sourceHeight = Math.Max(1, (int)Math.Round(image.Width / targetRatio));
                source = new Rectangle(0, (image.Height - sourceHeight) / 2, image.Width, sourceHeight);
            }

            using var attributes = new ImageAttributes();
            var matrix = new ColorMatrix { Matrix33 = Math.Clamp(opacity, 0F, 1F) };
            attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            graphics.DrawImage(image, bounds, source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _logoImage?.Dispose();
                _bannerImage?.Dispose();
                foreach (Image? image in _roomImages.Values)
                    image?.Dispose();
                _roomImages.Clear();
            }
            base.Dispose(disposing);
        }

        private sealed class RoomGuestGroupControls
        {
            public AvailableRoomInfo Room { get; }
            public Panel Container { get; }
            public Label RoomHeader { get; }
            public Label Guidance { get; }
            public Panel GuestRowsHost { get; }
            public Panel Note { get; }
            public List<GuestRowControls> Guests { get; } = new();
            public Button AddButton { get; set; } = null!;

            public RoomGuestGroupControls(
                AvailableRoomInfo room,
                Panel container,
                Label roomHeader,
                Label guidance,
                Panel guestRowsHost,
                Panel note)
            {
                Room = room;
                Container = container;
                RoomHeader = roomHeader;
                Guidance = guidance;
                GuestRowsHost = guestRowsHost;
                Note = note;
            }
        }

        private sealed class GuestRowControls
        {
            public Panel Card { get; set; } = null!;
            public Panel Heading { get; set; } = null!;
            public TableLayoutPanel Fields { get; set; } = null!;
            public Label TitleLabel { get; set; } = null!;
            public TextBox NameInput { get; set; } = null!;
            public ComboBox DocumentTypeInput { get; set; } = null!;
            public TextBox DocumentNumberInput { get; set; } = null!;
            public Button ActionButton { get; set; } = null!;
        }
    }
}
