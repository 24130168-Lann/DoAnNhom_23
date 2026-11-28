using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CanariaHotel
{
    // Dữ liệu yêu cầu được chuyển từ màn hình chọn hình thức thuê.
    public sealed class RequestedRoomType
    {
        public string Name { get; }
        public int Quantity { get; }
        public int HourlyPrice { get; }
        public int DailyPrice { get; }

        public RequestedRoomType(string name, int quantity, int hourlyPrice, int dailyPrice)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Quantity = quantity;
            HourlyPrice = hourlyPrice;
            DailyPrice = dailyPrice;
        }
    }

    public sealed class RoomSearchRequest
    {
        public bool IsHourly { get; }
        public DateTime CheckIn { get; }
        public DateTime ExpectedCheckOut { get; }
        public int DurationHours { get; }
        public IReadOnlyList<RequestedRoomType> RequestedTypes { get; }
        public int TotalRequestedRooms => RequestedTypes.Sum(x => x.Quantity);

        public RoomSearchRequest(
            bool isHourly,
            DateTime checkIn,
            DateTime expectedCheckOut,
            int durationHours,
            IReadOnlyList<RequestedRoomType> requestedTypes)
        {
            IsHourly = isHourly;
            CheckIn = checkIn;
            ExpectedCheckOut = expectedCheckOut;
            DurationHours = durationHours;
            RequestedTypes = requestedTypes ?? throw new ArgumentNullException(nameof(requestedTypes));
        }
    }

    // Mỗi đối tượng là một phòng vật lý được trả về từ DP-02/DP-04.
    // Khi kết nối SQLite, thay nguồn dữ liệu minh họa bằng repository, giữ nguyên giao diện.
    public sealed class AvailableRoomInfo
    {
        public string RoomNumber { get; init; } = string.Empty;
        public string RoomType { get; init; } = string.Empty;
        public string Floor { get; init; } = string.Empty;
        public string RoomPool { get; init; } = string.Empty;
        public bool IsAvailable { get; init; } = true;
    }

    public sealed class RoomSelectionConfirmedEventArgs : EventArgs
    {
        public IReadOnlyList<AvailableRoomInfo> SelectedRooms { get; }

        public RoomSelectionConfirmedEventArgs(IReadOnlyList<AvailableRoomInfo> selectedRooms)
        {
            SelectedRooms = selectedRooms ?? throw new ArgumentNullException(nameof(selectedRooms));
        }
    }

    // Màn hình 02 – Chọn phòng còn trống. Đây là UserControl, không mở cửa sổ mới.
    public sealed class FormChonPhong : UserControl
    {
        private readonly Color _navy = ColorTranslator.FromHtml("#183653");
        private readonly Color _navyDark = ColorTranslator.FromHtml("#142B45");
        private readonly Color _navyMuted = ColorTranslator.FromHtml("#687A91");
        private readonly Color _border = ColorTranslator.FromHtml("#D9E3EF");
        private readonly Color _page = ColorTranslator.FromHtml("#F4F7FB");
        private readonly Color _paleBlue = ColorTranslator.FromHtml("#E8EEF6");
        private readonly Color _greenBack = ColorTranslator.FromHtml("#E7F3EA");
        private readonly Color _greenText = ColorTranslator.FromHtml("#286047");
        private const string FontName = "Segoe UI";

        private readonly RoomSearchRequest _request;
        private readonly List<AvailableRoomInfo> _rooms;
        private readonly HashSet<string> _selectedRoomNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, RoomCardParts> _roomCards = new Dictionary<string, RoomCardParts>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Image?> _roomImages = new Dictionary<string, Image?>(StringComparer.OrdinalIgnoreCase);

        private Image? _logoImage;
        private Image? _bannerImage;
        private Panel _cardsHost = null!;
        private FlowLayoutPanel _roomsFlow = null!;
        private PictureBox _summaryImage = null!;
        private Label _summaryMode = null!;
        private Label _summaryRoomTypes = null!;
        private Label _summaryCheckIn = null!;
        private Label _summaryCheckOut = null!;
        private Label _summaryDuration = null!;
        private Label _summarySelectedCount = null!;
        private Label _summaryRoomNumbers = null!;
        private Label _instruction = null!;
        private Button _confirmButton = null!;
        private Label _headingDetails = null!;
        private bool _isBuildingCards;

        public event EventHandler? BackRequested;
        public event EventHandler<RoomSelectionConfirmedEventArgs>? RoomsConfirmed;

        public FormChonPhong(RoomSearchRequest request, IEnumerable<AvailableRoomInfo>? availableRooms = null)
        {
            _request = request ?? throw new ArgumentNullException(nameof(request));
            string requiredPool = request.IsHourly ? "THEO_GIO" : "THEO_NGAY";
            var requestedTypeNames = request.RequestedTypes
                .Select(x => x.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            _rooms = (availableRooms ?? CreateDemoRooms(request))
                .Where(x => x.IsAvailable
                    && requestedTypeNames.Contains(x.RoomType)
                    && string.Equals(x.RoomPool, requiredPool, StringComparison.OrdinalIgnoreCase))
                .ToList();

            Dock = DockStyle.Fill;
            BackColor = _page;
            Font = new Font(FontName, 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Inherit;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            LoadAssets();
            BuildInterface();
            BuildRoomCards();
            UpdateSummary();
        }

        private void LoadAssets()
        {
            _logoImage = LoadAsset("logoca-crop.png") ?? LoadAsset("logoca.jpg");
            _bannerImage = LoadAsset("sanhkhachsan-banner.jpg") ?? LoadAsset("sanhkhachsan.jpg");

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
                    // Thử đường dẫn tiếp theo nếu file ảnh chưa sẵn sàng hoặc không đọc được.
                }
            }

            return null;
        }

        private static IEnumerable<AvailableRoomInfo> CreateDemoRooms(RoomSearchRequest request)
        {
            var catalog = new Dictionary<string, (string Floor, string[] Numbers)>(StringComparer.OrdinalIgnoreCase)
            {
                ["Phòng thường"] = ("Tầng 1", new[] { "101", "102", "103", "105", "108" }),
                ["Phòng đôi"] = ("Tầng 2", new[] { "205", "208", "212", "215", "218" }),
                ["Phòng tầm trung"] = ("Tầng 3", new[] { "305", "308", "312", "315", "318" }),
                ["Phòng VIP"] = ("Tầng 5", new[] { "501", "505", "508", "510", "512" })
            };

            string pool = request.IsHourly ? "THEO_GIO" : "THEO_NGAY";
            foreach (RequestedRoomType requested in request.RequestedTypes)
            {
                if (!catalog.TryGetValue(requested.Name, out var data))
                    continue;

                int count = Math.Min(data.Numbers.Length, Math.Max(3, requested.Quantity));
                for (int i = 0; i < count; i++)
                {
                    yield return new AvailableRoomInfo
                    {
                        RoomNumber = data.Numbers[i],
                        RoomType = requested.Name,
                        Floor = data.Floor,
                        RoomPool = pool,
                        IsAvailable = true
                    };
                }
            }
        }

        private void BuildInterface()
        {
            var root = new TableLayoutPanel
            {
                Name = "pnlChonPhongRoot",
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
            root.Controls.Add(CanariaScreenChrome.BuildProgress(2), 0, 1);
            root.Controls.Add(BuildMainContent(), 0, 2);
            root.Controls.Add(CanariaScreenChrome.BuildFooter(_page), 0, 3);
            Controls.Add(root);
        }

        // state: 0 = chưa tới, 1 = hoàn tất, 2 = đang thực hiện.
        private Control BuildMainContent()
        {
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(24, 8, 24, 8),
                BackColor = _page,
                Margin = Padding.Empty
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 71.5F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28.5F));
            body.Controls.Add(BuildLeftContent(), 0, 0);

            var summaryHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8, 2, 0, 0),
                BackColor = _page
            };
            summaryHost.Controls.Add(BuildSummary());
            body.Controls.Add(summaryHost, 1, 0);
            return body;
        }

        private Control BuildLeftContent()
        {
            var left = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(6, 0, 18, 0),
                BackColor = _page,
                Margin = Padding.Empty
            };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 78F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 104F));

            left.Controls.Add(BuildHeading(), 0, 0);
            left.Controls.Add(BuildRoomList(), 0, 1);
            left.Controls.Add(BuildBottomActions(), 0, 2);
            return left;
        }

        private Control BuildHeading()
        {
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = _page };
            var bed = MakeLabel("▰", 26F, _navy, true);
            bed.Location = new Point(0, 7);
            bed.Size = new Size(40, 38);
            bed.TextAlign = ContentAlignment.MiddleCenter;

            var title = MakeLabel("Chọn phòng còn trống", 22F, _navy, true);
            title.Font = new Font("Palatino Linotype", 22F, FontStyle.Bold);
            title.Location = new Point(48, 0);
            title.Size = new Size(600, 39);
            title.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            title.AutoEllipsis = true;

            string modeName = _request.IsHourly ? "Thuê theo giờ" : "Thuê theo ngày";
            string typeSummary = string.Join(" · ", _request.RequestedTypes.Select(x => x.Name));
            string quantitySummary = _request.TotalRequestedRooms + " phòng";
            _headingDetails = MakeLabel(
                modeName + "  •  " + typeSummary + "  •  " + quantitySummary,
                12F,
                _navy,
                true);
            _headingDetails.Font = new Font("Palatino Linotype", 13.5F, FontStyle.Bold);
            _headingDetails.Location = new Point(50, 39);
            _headingDetails.Size = new Size(760, 24);
            _headingDetails.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _headingDetails.AutoEllipsis = true;

            var subtitle = MakeLabel("Các phòng dưới đây phù hợp với lựa chọn của bạn", 10.6F, _navyMuted, false);
            subtitle.Location = new Point(50, 63);
            subtitle.Size = new Size(760, 20);
            subtitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            subtitle.AutoEllipsis = true;

            panel.Controls.Add(bed);
            panel.Controls.Add(title);
            panel.Controls.Add(_headingDetails);
            panel.Controls.Add(subtitle);
            panel.Resize += (_, _) =>
            {
                int textWidth = Math.Max(180, panel.ClientSize.Width - 58);
                title.Width = textWidth;
                _headingDetails.Width = textWidth;
                subtitle.Width = textWidth;
            };
            return panel;
        }

        private Control BuildRoomList()
        {
            _cardsHost = new Panel
            {
                Name = "pnlDanhSachPhong",
                Dock = DockStyle.Fill,
                BackColor = _page,
                Padding = new Padding(0, 2, 2, 2)
            };

            _roomsFlow = new FlowLayoutPanel
            {
                Name = "flpPhongTrong",
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = _page,
                Padding = new Padding(0, 2, 6, 8),
                Margin = Padding.Empty
            };

            _roomsFlow.Resize += (_, _) => LayoutRoomCards();
            _cardsHost.Controls.Add(_roomsFlow);
            return _cardsHost;
        }

        private void BuildRoomCards()
        {
            _isBuildingCards = true;
            _roomsFlow.SuspendLayout();
            _roomsFlow.Controls.Clear();
            _roomCards.Clear();

            foreach (AvailableRoomInfo room in _rooms)
            {
                Panel card = CreateRoomCard(room);
                _roomsFlow.Controls.Add(card);
            }

            _roomsFlow.ResumeLayout(true);
            _isBuildingCards = false;
            LayoutRoomCards();

            if (_rooms.Count == 0)
            {
                var empty = MakeLabel(
                    "Không có phòng phù hợp trong danh sách trả về. Vui lòng liên hệ quầy lễ tân.",
                    12F,
                    _navyMuted,
                    false);
                empty.Dock = DockStyle.Top;
                empty.Height = 72;
                empty.TextAlign = ContentAlignment.MiddleCenter;
                _roomsFlow.Controls.Add(empty);
            }
        }

        private void LayoutRoomCards()
        {
            if (_isBuildingCards || _roomsFlow == null || _roomsFlow.ClientSize.Width <= 0)
                return;

            int availableWidth = Math.Max(260, _roomsFlow.ClientSize.Width - 28);
            int columns = availableWidth >= 780 ? 3 : availableWidth >= 520 ? 2 : 1;
            int gaps = columns * 14;
            int cardWidth = Math.Max(240, (availableWidth - gaps) / columns);

            foreach (Control control in _roomsFlow.Controls)
            {
                if (control is Panel panel && panel.Tag is AvailableRoomInfo)
                    panel.Width = cardWidth;
            }
        }

        private Panel CreateRoomCard(AvailableRoomInfo room)
        {
            var card = new Panel
            {
                Name = "cardPhong" + room.RoomNumber,
                Width = 300,
                Height = 370,
                Margin = new Padding(6, 4, 8, 6),
                BackColor = Color.White,
                Padding = new Padding(8),
                Tag = room,
                Cursor = Cursors.Hand
            };

            var image = new CoverImagePanel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorTranslator.FromHtml("#E9EEF4"),
                SourceImage = GetRoomImage(room.RoomType),
                Margin = Padding.Empty
            };

            var title = MakeLabel("Phòng " + room.RoomNumber, 20F, _navy, true);
            title.Font = new Font("Palatino Linotype", 20F, FontStyle.Bold);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleCenter;

            var roomType = MakeLabel(room.RoomType + "  ·  " + room.Floor, 10.8F, _navyMuted, false);
            roomType.Dock = DockStyle.Fill;
            roomType.TextAlign = ContentAlignment.MiddleCenter;

            var status = CreateAvailabilityPill(_request.IsHourly ? "Trống thực tế" : "Phù hợp thời gian", true);
            status.Dock = DockStyle.Fill;

            var divider = new Panel { Dock = DockStyle.Fill, Height = 1, BackColor = _border };

            var pool = MakeLabel(
                _request.IsHourly ? "◉   Quỹ thuê theo giờ" : "◉   Quỹ thuê theo ngày",
                10.6F,
                _navy,
                false);
            pool.Dock = DockStyle.Fill;
            pool.TextAlign = ContentAlignment.MiddleCenter;

            var selectedNote = MakeLabel("Chạm để chọn phòng", 9.2F, _navyMuted, false);
            selectedNote.Dock = DockStyle.Fill;
            selectedNote.TextAlign = ContentAlignment.MiddleCenter;

            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 188F));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 1F));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            content.Controls.Add(image, 0, 0);
            content.Controls.Add(title, 0, 1);
            content.Controls.Add(roomType, 0, 2);
            content.Controls.Add(status, 0, 3);
            content.Controls.Add(divider, 0, 4);

            var bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
            bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
            bottom.Controls.Add(pool, 0, 0);
            bottom.Controls.Add(selectedNote, 0, 1);
            content.Controls.Add(bottom, 0, 5);

            card.Controls.Add(content);
            card.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                bool selected = _selectedRoomNumbers.Contains(room.RoomNumber);
                Rectangle bounds = new Rectangle(1, 1, Math.Max(1, card.Width - 3), Math.Max(1, card.Height - 3));
                using var path = CreateRoundedRectangle(bounds, 13);
                using var pen = new Pen(selected ? _navy : _border, selected ? 2.1F : 1.2F);
                e.Graphics.DrawPath(pen, path);

                if (selected)
                {
                    using var brush = new SolidBrush(_navy);
                    e.Graphics.FillEllipse(brush, card.Width - 48, 14, 30, 30);
                    using var checkFont = new Font(FontName, 13F, FontStyle.Bold);
                    TextRenderer.DrawText(e.Graphics, "✓", checkFont,
                        new Rectangle(card.Width - 48, 13, 30, 30), Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };

            _roomCards[room.RoomNumber] = new RoomCardParts(card, selectedNote);
            AttachCardClick(card, () => ToggleRoom(room));
            return card;
        }

        private Control CreateAvailabilityPill(string text, bool available)
        {
            var host = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(8, 3, 8, 3) };
            var pill = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = available ? _greenBack : _paleBlue,
                Padding = new Padding(6, 0, 6, 0)
            };
            var label = MakeLabel("✓   " + text, 10.2F, available ? _greenText : _navy, true);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleCenter;
            pill.Controls.Add(label);
            host.Controls.Add(pill);
            return host;
        }

        private void ToggleRoom(AvailableRoomInfo room)
        {
            if (!room.IsAvailable)
                return;

            bool wasSelected = _selectedRoomNumbers.Contains(room.RoomNumber);
            if (wasSelected)
            {
                _selectedRoomNumbers.Remove(room.RoomNumber);
            }
            else
            {
                if (_request.IsHourly)
                {
                    // THEO_GIO: mỗi lượt đặt chỉ có đúng một phòng.
                    _selectedRoomNumbers.Clear();
                    _selectedRoomNumbers.Add(room.RoomNumber);
                }
                else
                {
                    int requiredForType = _request.RequestedTypes
                        .Where(x => string.Equals(x.Name, room.RoomType, StringComparison.OrdinalIgnoreCase))
                        .Sum(x => x.Quantity);
                    int selectedForType = _rooms
                        .Where(x => string.Equals(x.RoomType, room.RoomType, StringComparison.OrdinalIgnoreCase)
                                    && _selectedRoomNumbers.Contains(x.RoomNumber))
                        .Count();

                    if (selectedForType >= requiredForType)
                    {
                        MessageBox.Show(
                            "Bạn đã chọn đủ " + requiredForType + " phòng cho loại " + room.RoomType + ".",
                            "Đã đủ số lượng",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        return;
                    }
                    _selectedRoomNumbers.Add(room.RoomNumber);
                }
            }

            UpdateRoomCardAppearance();
            UpdateSummary();
        }

        private void UpdateRoomCardAppearance()
        {
            foreach (AvailableRoomInfo room in _rooms)
            {
                if (!_roomCards.TryGetValue(room.RoomNumber, out RoomCardParts? parts))
                    continue;

                bool selected = _selectedRoomNumbers.Contains(room.RoomNumber);
                parts.Card.BackColor = selected ? ColorTranslator.FromHtml("#F5F8FD") : Color.White;
                parts.Card.Invalidate();
                parts.SelectionNote.Text = selected ? "✓   Đã chọn" : "Chạm để chọn phòng";
                parts.SelectionNote.ForeColor = selected ? _navy : _navyMuted;
            }
        }

        private void UpdateSummary()
        {
            _summaryMode.Text = _request.IsHourly ? "Theo giờ" : "Theo ngày";
            string types = string.Join(", ", _request.RequestedTypes.Select(x => x.Name).Distinct());
            _summaryRoomTypes.Text = types;
            _summaryCheckIn.Text = _request.CheckIn.ToString("HH:mm, dd/MM/yyyy");
            _summaryCheckOut.Text = _request.ExpectedCheckOut.ToString("HH:mm, dd/MM/yyyy");

            if (_request.IsHourly)
                _summaryDuration.Text = _request.DurationHours + " giờ";
            else
            {
                int nights = Math.Max(1, (_request.ExpectedCheckOut.Date - _request.CheckIn.Date).Days);
                _summaryDuration.Text = nights + (nights == 1 ? " đêm" : " đêm");
            }

            _summarySelectedCount.Text = _selectedRoomNumbers.Count + " / " + _request.TotalRequestedRooms + " phòng";
            string names = string.Join(", ", _selectedRoomNumbers.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            _summaryRoomNumbers.Text = string.IsNullOrWhiteSpace(names) ? "Chưa chọn" : names;

            AvailableRoomInfo? previewRoom = _rooms.FirstOrDefault(x => _selectedRoomNumbers.Contains(x.RoomNumber))
                ?? _rooms.FirstOrDefault();
            _summaryImage.Image = previewRoom == null ? null : GetRoomImage(previewRoom.RoomType);
            _summaryImage.Invalidate();

            bool canConfirm = IsSelectionComplete();
            _confirmButton.Enabled = canConfirm;
            _confirmButton.BackColor = canConfirm ? _navy : ColorTranslator.FromHtml("#AAB7C6");
            _confirmButton.Cursor = canConfirm ? Cursors.Hand : Cursors.Default;

            _instruction.Text = canConfirm
                ? "Đã chọn đủ số lượng phòng. Bạn có thể xác nhận để tiếp tục."
                : "Vui lòng chọn đủ " + _request.TotalRequestedRooms + " phòng theo yêu cầu để tiếp tục.";
        }

        private bool IsSelectionComplete()
        {
            if (_selectedRoomNumbers.Count != _request.TotalRequestedRooms)
                return false;

            foreach (RequestedRoomType required in _request.RequestedTypes)
            {
                int selected = _rooms.Count(x =>
                    string.Equals(x.RoomType, required.Name, StringComparison.OrdinalIgnoreCase)
                    && _selectedRoomNumbers.Contains(x.RoomNumber));
                if (selected != required.Quantity)
                    return false;
            }
            return true;
        }

        private Control BuildSummary()
        {
            var borderPanel = new Panel
            {
                Name = "pnlThongTinThuePhong",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10)
            };
            borderPanel.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = CreateRoundedRectangle(
                    new Rectangle(1, 1, Math.Max(1, borderPanel.Width - 3), Math.Max(1, borderPanel.Height - 3)), 14);
                using var pen = new Pen(_border, 1.2F);
                e.Graphics.DrawPath(pen, path);
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 10,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 176F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var title = MakeLabel("Thông tin thuê phòng", 15F, Color.White, true);
            title.Font = new Font("Palatino Linotype", 15F, FontStyle.Bold);
            title.Dock = DockStyle.Fill;
            title.BackColor = _navyDark;
            title.Padding = new Padding(10, 0, 0, 0);
            title.TextAlign = ContentAlignment.MiddleLeft;

            _summaryImage = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = ColorTranslator.FromHtml("#E9EEF4"),
                SizeMode = PictureBoxSizeMode.Zoom,
                Margin = new Padding(0, 0, 0, 4)
            };

            _summaryMode = CreateSummaryValue();
            _summaryRoomTypes = CreateSummaryValue();
            _summaryCheckIn = CreateSummaryValue();
            _summaryCheckOut = CreateSummaryValue();
            _summaryDuration = CreateSummaryValue();
            _summarySelectedCount = CreateSummaryValue();
            _summaryRoomNumbers = CreateSummaryValue();

            var notePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _paleBlue,
                Padding = new Padding(9, 5, 9, 5)
            };
            _instruction = MakeLabel("", 9.5F, _navy, false);
            _instruction.Dock = DockStyle.Fill;
            _instruction.TextAlign = ContentAlignment.MiddleLeft;
            notePanel.Controls.Add(_instruction);

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(_summaryImage, 0, 1);
            layout.Controls.Add(CreateSummaryRow("◷", "Hình thức thuê", _summaryMode), 0, 2);
            layout.Controls.Add(CreateSummaryRow("▣", "Loại phòng", _summaryRoomTypes), 0, 3);
            layout.Controls.Add(CreateSummaryRow("▣", "Nhận phòng", _summaryCheckIn), 0, 4);
            layout.Controls.Add(CreateSummaryRow("⌛", "Dự kiến trả", _summaryCheckOut), 0, 5);
            layout.Controls.Add(CreateSummaryRow("◷", "Thời lượng", _summaryDuration), 0, 6);
            layout.Controls.Add(CreateSummaryRow("▤", "Số phòng", _summarySelectedCount), 0, 7);
            layout.Controls.Add(CreateSummaryRow("▣", "Phòng đã chọn", _summaryRoomNumbers), 0, 8);
            layout.Controls.Add(notePanel, 0, 9);
            borderPanel.Controls.Add(layout);
            return borderPanel;
        }

        private Label CreateSummaryValue()
        {
            var label = MakeLabel("—", 9.8F, _navy, true);
            label.TextAlign = ContentAlignment.MiddleRight;
            label.AutoEllipsis = true;
            return label;
        }

        private Control CreateSummaryRow(string iconText, string name, Label value)
        {
            var row = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = Padding.Empty };
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));

            var icon = MakeLabel(iconText, 17F, _navy, true);
            icon.Dock = DockStyle.Fill;
            icon.TextAlign = ContentAlignment.MiddleCenter;
            var label = MakeLabel(name, 9.8F, _navyMuted, false);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            value.Dock = DockStyle.Fill;
            grid.Controls.Add(icon, 0, 0);
            grid.Controls.Add(label, 1, 0);
            grid.Controls.Add(value, 2, 0);
            row.Controls.Add(grid);

            var line = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = _border };
            row.Controls.Add(line);
            line.BringToFront();
            return row;
        }

        private Control BuildBottomActions()
        {
            var area = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = _page,
                Margin = Padding.Empty,
                Padding = new Padding(0, 2, 0, 0)
            };
            area.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            area.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            string noteText = _request.IsHourly
                ? "Thuê theo giờ chỉ chọn 01 phòng trong mỗi lượt đặt."
                : "Vui lòng chọn đúng số lượng phòng cho từng loại phòng đã yêu cầu.";
            var note = MakeLabel("ⓘ   " + noteText, 9.8F, _navyMuted, false);
            note.Dock = DockStyle.Fill;
            note.TextAlign = ContentAlignment.MiddleLeft;

            var buttons = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = _page,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));

            var backHost = new Panel { Dock = DockStyle.Fill, BackColor = _page };
            var back = MakeButton("‹   Quay lại", false);
            back.Size = new Size(220, 50);
            back.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            back.Location = new Point(0, 1);
            back.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
            backHost.Controls.Add(back);

            var confirmHost = new Panel { Dock = DockStyle.Fill, BackColor = _page };
            _confirmButton = MakeButton("✓   Xác nhận chọn phòng   →", true);
            _confirmButton.Size = new Size(520, 52);
            _confirmButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _confirmButton.Location = new Point(0, 0);
            _confirmButton.Enabled = false;
            _confirmButton.Click += (_, _) => ConfirmSelection();
            confirmHost.Controls.Add(_confirmButton);
            confirmHost.Resize += (_, _) =>
            {
                int width = Math.Min(520, Math.Max(260, confirmHost.ClientSize.Width - 4));
                _confirmButton.Width = width;
                _confirmButton.Left = Math.Max(0, confirmHost.ClientSize.Width - width);
            };

            buttons.Controls.Add(backHost, 0, 0);
            buttons.Controls.Add(confirmHost, 1, 0);
            area.Controls.Add(note, 0, 0);
            area.Controls.Add(buttons, 0, 1);
            return area;
        }

        private void ConfirmSelection()
        {
            if (!IsSelectionComplete())
            {
                MessageBox.Show(
                    "Vui lòng chọn đủ số lượng phòng theo yêu cầu.",
                    "Chưa chọn đủ phòng",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            var selected = _rooms
                .Where(x => _selectedRoomNumbers.Contains(x.RoomNumber))
                .OrderBy(x => x.RoomType, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.RoomNumber, StringComparer.OrdinalIgnoreCase)
                .ToList();

            RoomsConfirmed?.Invoke(this, new RoomSelectionConfirmedEventArgs(selected));
        }

        private Image? GetRoomImage(string roomType)
        {
            return _roomImages.TryGetValue(roomType, out Image? image) ? image : null;
        }

        private void AttachCardClick(Control control, Action action)
        {
            control.Cursor = Cursors.Hand;
            control.Click += (_, _) => action();
            foreach (Control child in control.Controls)
                AttachCardClick(child, action);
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

        private static GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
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

        private sealed class RoomCardParts
        {
            public Panel Card { get; }
            public Label SelectionNote { get; }
            public RoomCardParts(Panel card, Label selectionNote)
            {
                Card = card;
                SelectionNote = selectionNote;
            }
        }

        private sealed class CoverImagePanel : Panel
        {
            public Image? SourceImage;

            public CoverImagePanel()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (SourceImage == null)
                {
                    using var brush = new SolidBrush(BackColor);
                    e.Graphics.FillRectangle(brush, ClientRectangle);
                    TextRenderer.DrawText(e.Graphics, "Chưa có hình ảnh phòng", Font,
                        ClientRectangle, ColorTranslator.FromHtml("#687A91"),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    return;
                }
                e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                DrawImageCover(e.Graphics, SourceImage, ClientRectangle, 1F);
            }
        }
    }
}
