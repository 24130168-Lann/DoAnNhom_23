
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CanariaHotel
{
    // ---------------------------------------------------------------------
    // DATA CONTRACTS – dữ liệu đặt trước và kết quả check-in.
    // Khi nối SQLite, repository chỉ cần trả về các đối tượng này.
    // ---------------------------------------------------------------------
    public sealed class PrebookedRoomLineInfo
    {
        public int DetailId { get; }
        public string RoomType { get; }
        public string? AssignedRoomNumber { get; }
        public IReadOnlyList<AvailableRoomInfo> AvailableRooms { get; }

        public PrebookedRoomLineInfo(
            int detailId,
            string roomType,
            IEnumerable<AvailableRoomInfo> availableRooms,
            string? assignedRoomNumber = null)
        {
            DetailId = detailId;
            RoomType = roomType ?? throw new ArgumentNullException(nameof(roomType));
            AvailableRooms = (availableRooms ?? throw new ArgumentNullException(nameof(availableRooms))).ToList();
            AssignedRoomNumber = assignedRoomNumber;
        }
    }

    public sealed class PrebookedReservationInfo
    {
        public string BookingCode { get; }
        public string BookerName { get; }
        public string PhoneNumber { get; }
        public string DocumentType { get; }
        public string DocumentNumber { get; }
        public DateTime CheckInAt { get; }
        public DateTime ExpectedCheckOutAt { get; }
        public decimal DepositPaid { get; }
        public string Status { get; }
        public IReadOnlyList<PrebookedRoomLineInfo> RoomLines { get; }
        public bool IsDemoData { get; }

        public PrebookedReservationInfo(
            string bookingCode,
            string bookerName,
            string phoneNumber,
            string documentType,
            string documentNumber,
            DateTime checkInAt,
            DateTime expectedCheckOutAt,
            decimal depositPaid,
            string status,
            IEnumerable<PrebookedRoomLineInfo> roomLines,
            bool isDemoData = false)
        {
            BookingCode = bookingCode;
            BookerName = bookerName;
            PhoneNumber = phoneNumber;
            DocumentType = documentType;
            DocumentNumber = documentNumber;
            CheckInAt = checkInAt;
            ExpectedCheckOutAt = expectedCheckOutAt;
            DepositPaid = depositPaid;
            Status = status;
            RoomLines = (roomLines ?? throw new ArgumentNullException(nameof(roomLines))).ToList();
            IsDemoData = isDemoData;
        }
    }

    public sealed class ReservationLookupRequestedEventArgs : EventArgs
    {
        public string BookingCode { get; }
        public string BookerName { get; }
        public string PhoneNumber { get; }
        public string DocumentType { get; }
        public string DocumentNumber { get; }

        public ReservationLookupRequestedEventArgs(
            string bookingCode,
            string bookerName,
            string phoneNumber,
            string documentType,
            string documentNumber)
        {
            BookingCode = bookingCode;
            BookerName = bookerName;
            PhoneNumber = phoneNumber;
            DocumentType = documentType;
            DocumentNumber = documentNumber;
        }
    }

    public sealed class CheckInGuestInfo
    {
        public string FullName { get; }
        public string? DocumentType { get; }
        public string? DocumentNumber { get; }

        public CheckInGuestInfo(string fullName, string? documentType, string? documentNumber)
        {
            FullName = fullName;
            DocumentType = documentType;
            DocumentNumber = documentNumber;
        }
    }

    public sealed class CheckInRequestedEventArgs : EventArgs
    {
        public PrebookedReservationInfo Reservation { get; }
        public IReadOnlyDictionary<int, AvailableRoomInfo> SelectedRooms { get; }
        public IReadOnlyDictionary<int, IReadOnlyList<CheckInGuestInfo>> GuestsByRoomLine { get; }

        public CheckInRequestedEventArgs(
            PrebookedReservationInfo reservation,
            IDictionary<int, AvailableRoomInfo> selectedRooms,
            IDictionary<int, IReadOnlyList<CheckInGuestInfo>> guestsByRoomLine)
        {
            Reservation = reservation;
            SelectedRooms = new Dictionary<int, AvailableRoomInfo>(selectedRooms);
            GuestsByRoomLine = new Dictionary<int, IReadOnlyList<CheckInGuestInfo>>(guestsByRoomLine);
        }
    }

    /// <summary>
    /// Nhánh khách đã đặt trước: 1. Tra cứu đặt phòng, 2. Chọn phòng,
    /// 3. Xác thực check-in. Sau khi hoàn tất, hiện thông báo nhận chìa khóa.
    /// Đây là UserControl, hiển thị trong FormManHinh00, không mở cửa sổ mới.
    /// </summary>
    public sealed class FormCheckInDatTruoc : UserControl
    {
        private static readonly Color Navy = ColorTranslator.FromHtml("#183653");
        private static readonly Color NavyDark = ColorTranslator.FromHtml("#142B45");
        private static readonly Color Muted = ColorTranslator.FromHtml("#687A91");
        private static readonly Color Border = ColorTranslator.FromHtml("#D9E3EF");
        private static readonly Color Page = ColorTranslator.FromHtml("#F4F7FB");
        private static readonly Color PaleBlue = ColorTranslator.FromHtml("#E8EEF6");
        private static readonly Color PaleGreen = ColorTranslator.FromHtml("#E7F3EA");
        private static readonly Color Green = ColorTranslator.FromHtml("#286047");
        private static readonly Color Danger = ColorTranslator.FromHtml("#B54747");
        private const string UiFont = "Segoe UI";
        private const string BrandFont = "Palatino Linotype";

        private enum PageState { Lookup = 1, ChooseRoom = 2, ConfirmCheckIn = 3, Success = 4 }

        private readonly Dictionary<string, Image?> _roomImages = new(StringComparer.OrdinalIgnoreCase);
        private Image? _logoImage;
        private Image? _bannerImage;
        private PageState _pageState = PageState.Lookup;
        private PrebookedReservationInfo? _reservation;
        private readonly Dictionary<int, AvailableRoomInfo> _selectedRooms = new();
        private readonly Dictionary<int, List<GuestRowControls>> _guestRows = new();

        private TextBox _bookingCodeInput = null!;
        private TextBox _bookerNameInput = null!;
        private TextBox _phoneInput = null!;
        private ComboBox _documentTypeInput = null!;
        private TextBox _documentNumberInput = null!;
        private Label _lookupMessage = null!;
        private Button _chooseContinueButton = null!;
        private Button _checkInButton = null!;
        private Panel _pageHost = null!;
        private Panel _roomListHost = null!;
        private Panel _guestListHost = null!;
        private Control _summaryBookingCode = null!;
        private Control _summaryRoomType = null!;
        private Control _summaryRoomNumbers = null!;
        private Control _summaryCheckIn = null!;
        private Control _summaryCheckOut = null!;
        private Control _summaryDeposit = null!;
        private TableLayoutPanel _rootLayout = null!;
        private Control _progressControl = null!;

        public event EventHandler? BackRequested;
        public event EventHandler? ReturnHomeRequested;
        public event EventHandler<ReservationLookupRequestedEventArgs>? LookupRequested;
        public event EventHandler<CheckInRequestedEventArgs>? CheckInRequested;

        public FormCheckInDatTruoc()
        {
            Dock = DockStyle.Fill;
            BackColor = Page;
            Font = new Font(UiFont, 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Inherit;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            LoadAssets();
            BuildRoot();
            ShowLookupPage();
        }

        // API dành cho lớp điều phối/repository khi được kết nối SQLite.
        public void ShowReservationResult(PrebookedReservationInfo reservation)
        {
            if (reservation == null)
                throw new ArgumentNullException(nameof(reservation));
            if (reservation.RoomLines.Count == 0)
            {
                ShowLookupError("Đặt phòng này không có dòng phòng hợp lệ để check-in.");
                return;
            }
            if (!string.Equals(reservation.Status, "DA_DAT", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(reservation.Status, "DANG_O", StringComparison.OrdinalIgnoreCase))
            {
                ShowLookupError("Đặt phòng hiện không ở trạng thái cho phép check-in. Vui lòng liên hệ quầy lễ tân.");
                return;
            }

            _reservation = reservation;
            _selectedRooms.Clear();
            _guestRows.Clear();
            if (DateTime.Now.Date < reservation.CheckInAt.Date)
            {
                ShowLookupError("Chưa đến ngày nhận phòng của đặt phòng này. Vui lòng quay lại vào ngày nhận phòng.");
                return;
            }
            if (DateTime.Now >= reservation.ExpectedCheckOutAt)
            {
                ShowLookupError("Đã đến hoặc qua thời điểm trả phòng dự kiến. Vui lòng liên hệ quầy lễ tân để được hỗ trợ.");
                return;
            }
            ShowChooseRoomPage();
        }

        public void ShowLookupError(string message)
        {
            _lookupMessage.Text = message;
            _lookupMessage.ForeColor = Danger;
            _lookupMessage.Visible = true;
        }

        public void CompleteCheckIn()
        {
            ShowSuccessPage(isSimulation: false);
        }

        public void RejectCheckIn(string message)
        {
            MessageBox.Show(message, "Chưa thể check-in", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

        private static Image? LoadAsset(string fileName)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var candidates = new List<string>
            {
                Path.Combine(baseDir, "Assets", fileName),
                Path.Combine(Environment.CurrentDirectory, "Assets", fileName)
            };

            DirectoryInfo? directory = new DirectoryInfo(baseDir);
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
                catch (IOException) { }
                catch (ArgumentException) { }
            }
            return null;
        }

        private void BuildRoot()
        {
            _rootLayout = new TableLayoutPanel
            {
                Name = "tlpPrebookedCheckInRoot",
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Page,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            _rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, CanariaScreenChrome.HeaderHeight));
            _rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));
            _rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, CanariaScreenChrome.FooterHeight));

            _rootLayout.Controls.Add(CanariaScreenChrome.BuildHeader(_logoImage, _bannerImage), 0, 0);
            _progressControl = BuildThreeStepProgress();
            _rootLayout.Controls.Add(_progressControl, 0, 1);

            _pageHost = new Panel
            {
                Name = "pnlPrebookedPageHost",
                Dock = DockStyle.Fill,
                BackColor = Page,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            _rootLayout.Controls.Add(_pageHost, 0, 2);
            _rootLayout.Controls.Add(CanariaScreenChrome.BuildFooter(Page), 0, 3);
            Controls.Add(_rootLayout);
        }

        private Control BuildThreeStepProgress()
        {
            var host = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(38, 4, 38, 4),
                Margin = Padding.Empty
            };
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 5,
                RowCount = 1,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 3.5F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 3.5F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31F));

            string[] titles = { "Tra cứu đặt phòng", "Chọn phòng", "Xác thực check-in" };
            for (int i = 0; i < 3; i++)
            {
                int number = i + 1;
                int state = number < (int)_pageState ? 1 : number == (int)_pageState ? 2 : 0;
                grid.Controls.Add(BuildProgressStep(number, titles[i], state), i * 2, 0);
                if (i < 2)
                    grid.Controls.Add(BuildProgressConnector(), i * 2 + 1, 0);
            }
            host.Controls.Add(grid);
            return host;
        }

        private Control BuildProgressStep(int number, string title, int state)
        {
            var cell = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = Padding.Empty };
            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44F));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            var marker = new Panel { Size = new Size(36, 36), BackColor = Color.White, Margin = new Padding(0, 9, 0, 0) };
            marker.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var fill = new SolidBrush(state == 0 ? Color.White : Navy);
                using var border = new Pen(state == 0 ? Border : Navy, 1.3F);
                e.Graphics.FillEllipse(fill, 1, 1, 34, 34);
                e.Graphics.DrawEllipse(border, 1, 1, 34, 34);
                string text = state == 1 ? "✓" : number.ToString();
                TextRenderer.DrawText(e.Graphics, text, new Font(UiFont, 12F, FontStyle.Bold),
                    new Rectangle(0, 0, 36, 36), state == 0 ? Navy : Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };

            var label = new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 9.5F, state == 2 ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = state == 0 ? Muted : Navy,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                UseCompatibleTextRendering = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(3, 0, 2, 0)
            };
            content.Controls.Add(marker, 0, 0);
            content.Controls.Add(label, 1, 0);
            cell.Controls.Add(content);
            if (state == 2)
            {
                var underline = new Panel { Dock = DockStyle.Bottom, Height = 3, BackColor = Navy };
                cell.Controls.Add(underline);
            }
            return cell;
        }

        private static Control BuildProgressConnector()
        {
            var line = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = Padding.Empty };
            line.Paint += (_, e) =>
            {
                using var pen = new Pen(Border, 1.2F);
                int y = line.ClientSize.Height / 2;
                e.Graphics.DrawLine(pen, 1, y, Math.Max(1, line.ClientSize.Width - 1), y);
            };
            return line;
        }

        private void SetPage(Control page, PageState state)
        {
            _pageState = state;
            Control? old = _pageHost.Controls.Count > 0 ? _pageHost.Controls[0] : null;
            if (old != null)
            {
                _pageHost.Controls.Remove(old);
                old.Dispose();
            }

            // Cập nhật thanh tiến trình khi đổi bước.
            if (_progressControl != null)
            {
                _rootLayout.Controls.Remove(_progressControl);
                _progressControl.Dispose();
            }
            _progressControl = BuildThreeStepProgress();
            _rootLayout.Controls.Add(_progressControl, 0, 1);

            page.Dock = DockStyle.Fill;
            _pageHost.Controls.Add(page);
            page.BringToFront();
        }

        // -----------------------------------------------------------------
        // STEP 1 – LOOKUP
        // -----------------------------------------------------------------
        private void ShowLookupPage()
        {
            _bookingCodeInput = CreateTextBox("Nhập mã đặt phòng");
            _bookerNameInput = CreateTextBox("Nhập họ và tên đầy đủ");
            _phoneInput = CreateTextBox("Nhập số điện thoại đã đăng ký");
            _documentTypeInput = CreateComboBox("CCCD", "Hộ chiếu");
            _documentNumberInput = CreateTextBox("Nhập số CCCD hoặc hộ chiếu");
            if (_reservation != null)
            {
                _bookingCodeInput.Text = _reservation.BookingCode;
                _bookerNameInput.Text = _reservation.BookerName;
                _phoneInput.Text = _reservation.PhoneNumber;
                _documentTypeInput.SelectedItem = _reservation.DocumentType;
                _documentNumberInput.Text = _reservation.DocumentNumber;
            }
            _lookupMessage = MakeLabel("", 9.5F, Danger, false);
            _lookupMessage.Visible = false;

            var page = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Page,
                Padding = new Padding(24, 14, 24, 12),
                Margin = Padding.Empty
            };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70F));
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            var left = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Page,
                Padding = new Padding(0, 0, 18, 0),
                Margin = Padding.Empty
            };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 82F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 66F));

            var heading = BuildPageHeading("Tra cứu đặt phòng để check-in", "Vui lòng nhập đúng thông tin đã sử dụng khi đặt phòng.");
            left.Controls.Add(heading, 0, 0);
            left.Controls.Add(BuildLookupFormCard(), 0, 1);
            left.Controls.Add(BuildActionBar(
                CreateOutlineButton("‹   Quay lại", () => BackRequested?.Invoke(this, EventArgs.Empty)),
                CreatePrimaryButton("⌕   Tra cứu đặt phòng", LookupReservation)), 0, 2);

            page.Controls.Add(left, 0, 0);
            page.Controls.Add(BuildProcessPanel(), 1, 0);
            SetPage(page, PageState.Lookup);
        }

        private Control BuildLookupFormCard()
        {
            var card = CreateBorderCard();
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.Controls.Add(BuildDarkSectionTitle("THÔNG TIN XÁC THỰC ĐẶT PHÒNG"), 0, 0);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Color.White,
                Padding = new Padding(18, 12, 18, 10),
                Margin = Padding.Empty
            };
            for (int i = 0; i < 4; i++)
                body.RowStyles.Add(new RowStyle(SizeType.Percent, 21F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 16F));

            body.Controls.Add(BuildFieldRow("Mã đặt phòng", _bookingCodeInput, true), 0, 0);
            body.Controls.Add(BuildFieldRow("Họ và tên người đặt", _bookerNameInput, true), 0, 1);
            body.Controls.Add(BuildFieldRow("Số điện thoại", _phoneInput, true), 0, 2);
            body.Controls.Add(BuildDocumentFieldRow(), 0, 3);

            var note = new Panel { Dock = DockStyle.Fill, BackColor = PaleBlue, Margin = new Padding(0, 7, 0, 0), Padding = new Padding(12, 5, 12, 5) };
            var noteText = MakeLabel("ⓘ   Chúng tôi sử dụng 4 thông tin trên để xác thực đặt phòng của bạn. Không cần đăng nhập tài khoản.", 9.2F, Navy, false);
            noteText.Dock = DockStyle.Fill;
            noteText.TextAlign = ContentAlignment.MiddleLeft;
            _lookupMessage.Dock = DockStyle.Bottom;
            _lookupMessage.Height = 22;
            note.Controls.Add(noteText);
            note.Controls.Add(_lookupMessage);
            body.Controls.Add(note, 0, 4);
            layout.Controls.Add(body, 0, 1);
            card.Controls.Add(layout);
            return card;
        }

        private Control BuildDocumentFieldRow()
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White, Margin = Padding.Empty };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 69F));
            var label = MakeLabel("Loại giấy tờ và số giấy tờ *", 10.2F, NavyDark, false);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White, Margin = Padding.Empty };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
            _documentTypeInput.Margin = new Padding(3, 4, 8, 4);
            _documentNumberInput.Margin = new Padding(3, 4, 0, 4);
            fields.Controls.Add(_documentTypeInput, 0, 0);
            fields.Controls.Add(_documentNumberInput, 1, 0);
            row.Controls.Add(label, 0, 0);
            row.Controls.Add(fields, 1, 0);
            return row;
        }

        private Control BuildProcessPanel()
        {
            var card = CreateBorderCard();
            card.Padding = new Padding(10);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.White, Margin = Padding.Empty };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 225F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
            layout.Controls.Add(BuildDarkSectionTitle("QUY TRÌNH CHECK-IN"), 0, 0);
            var image = BuildPreviewImage("Phòng đôi");
            image.Margin = new Padding(0, 0, 0, 6);
            layout.Controls.Add(image, 0, 1);
            layout.Controls.Add(BuildStepDescription(1, "Xác thực đặt phòng của bạn"), 0, 2);
            layout.Controls.Add(BuildStepDescription(2, "Chọn phòng còn trống đúng loại đã đặt"), 0, 3);
            layout.Controls.Add(BuildStepDescription(3, "Xác nhận thông tin khách lưu trú và check-in"), 0, 4);
            card.Controls.Add(layout);
            return card;
        }

        private void LookupReservation()
        {
            _lookupMessage.Visible = false;
            string code = _bookingCodeInput.Text.Trim();
            string name = _bookerNameInput.Text.Trim();
            string phone = _phoneInput.Text.Trim();
            string documentType = Convert.ToString(_documentTypeInput.SelectedItem) ?? "CCCD";
            string documentNumber = _documentNumberInput.Text.Trim();

            if (code.Length == 0 || name.Length == 0 || phone.Length == 0 || documentNumber.Length == 0)
            {
                ShowLookupError("Vui lòng nhập đầy đủ cả 4 thông tin xác thực.");
                return;
            }
            if (!Regex.IsMatch(phone, @"^0\d{9}$"))
            {
                ShowLookupError("Số điện thoại phải gồm đúng 10 chữ số và bắt đầu bằng 0.");
                return;
            }
            if (documentType == "CCCD" && !Regex.IsMatch(documentNumber, @"^\d{12}$"))
            {
                ShowLookupError("Số CCCD phải gồm đúng 12 chữ số.");
                return;
            }
            if (documentType == "Hộ chiếu" && !Regex.IsMatch(documentNumber, @"^[A-Za-z0-9]{6,12}$"))
            {
                ShowLookupError("Số hộ chiếu phải gồm 6–12 ký tự chữ và số.");
                return;
            }

            var request = new ReservationLookupRequestedEventArgs(code, name, phone, documentType, documentNumber);
            _reservation = null;
            _selectedRooms.Clear();
            _guestRows.Clear();
            if (LookupRequested != null)
            {
                LookupRequested.Invoke(this, request);
                return; // Repository/controller sẽ gọi ShowReservationResult hoặc ShowLookupError.
            }

            // Chế độ minh họa để kiểm tra luồng giao diện trước khi nối DP-10/SQLite.
            if (IsDemoCredential(code, name, phone, documentType, documentNumber))
            {
                ShowReservationResult(CreateDemoReservation());
                return;
            }

            ShowLookupError("Không tìm thấy đặt phòng phù hợp. Vui lòng kiểm tra lại thông tin hoặc liên hệ quầy lễ tân.");
        }

        private static bool IsDemoCredential(string code, string name, string phone, string type, string number)
        {
            return string.Equals(code, "DP-DEMO-001", StringComparison.OrdinalIgnoreCase)
                && string.Equals(name, "Nguyễn Văn An", StringComparison.OrdinalIgnoreCase)
                && phone == "0901234567"
                && type == "CCCD"
                && number == "012345678901";
        }

        private PrebookedReservationInfo CreateDemoReservation()
        {
            DateTime checkIn = DateTime.Today.AddHours(14);
            DateTime checkOut = DateTime.Today.AddDays(1).AddHours(12);
            var options = new List<AvailableRoomInfo>
            {
                new AvailableRoomInfo { RoomNumber = "205", RoomType = "Phòng đôi", Floor = "Tầng 2", RoomPool = "THEO_NGAY", IsAvailable = true },
                new AvailableRoomInfo { RoomNumber = "208", RoomType = "Phòng đôi", Floor = "Tầng 2", RoomPool = "THEO_NGAY", IsAvailable = true },
                new AvailableRoomInfo { RoomNumber = "212", RoomType = "Phòng đôi", Floor = "Tầng 2", RoomPool = "THEO_NGAY", IsAvailable = true }
            };
            var line = new PrebookedRoomLineInfo(1, "Phòng đôi", options, "205");
            return new PrebookedReservationInfo(
                "DP-DEMO-001", "Nguyễn Văn An", "0901234567", "CCCD", "012345678901",
                checkIn, checkOut, 300000M, "DA_DAT", new[] { line }, true);
        }

        // -----------------------------------------------------------------
        // STEP 2 – CHOOSE ROOM
        // -----------------------------------------------------------------
        private void ShowChooseRoomPage()
        {
            if (_reservation == null)
                return;

            var page = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Page,
                Padding = new Padding(24, 14, 24, 12),
                Margin = Padding.Empty
            };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70F));
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Page, Padding = new Padding(0, 0, 18, 0), Margin = Padding.Empty };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 86F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 66F));

            var heading = BuildPageHeading("Chọn phòng còn trống", $"Đặt phòng của bạn: #{_reservation.BookingCode}  •  Thời gian lưu trú: {_reservation.CheckInAt:dd/MM/yyyy} – {_reservation.ExpectedCheckOutAt:dd/MM/yyyy}");
            left.Controls.Add(heading, 0, 0);

            _roomListHost = new Panel { Dock = DockStyle.Fill, BackColor = Page, AutoScroll = true, Margin = Padding.Empty };
            BuildRoomLineGroups(_roomListHost);
            left.Controls.Add(_roomListHost, 0, 1);

            _chooseContinueButton = CreatePrimaryButton("Tiếp tục   →", ConfirmRoomSelection);
            _chooseContinueButton.Enabled = AreAllRoomLinesSelected();
            left.Controls.Add(BuildActionBar(
                CreateOutlineButton("‹   Quay lại", () => ShowLookupPage()),
                _chooseContinueButton), 0, 2);

            page.Controls.Add(left, 0, 0);
            page.Controls.Add(BuildReservationSummaryPanel("THÔNG TIN ĐẶT PHÒNG", true), 1, 0);
            SetPage(page, PageState.ChooseRoom);
        }

        private void BuildRoomLineGroups(Control host)
        {
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Page,
                Padding = new Padding(0, 2, 8, 8),
                Margin = Padding.Empty
            };
            flow.SizeChanged += (_, _) =>
            {
                foreach (Control child in flow.Controls)
                    child.Width = Math.Max(500, flow.ClientSize.Width - 18);
            };
            foreach (PrebookedRoomLineInfo line in _reservation!.RoomLines)
            {
                var group = new Panel
                {
                    Width = Math.Max(500, flow.ClientSize.Width - 18),
                    Height = 360,
                    BackColor = Color.White,
                    Margin = new Padding(0, 0, 0, 14),
                    Padding = new Padding(12)
                };
                var title = MakeLabel($"{line.RoomType}  •  Phòng đã đặt", 13F, NavyDark, true);
                title.Dock = DockStyle.Top;
                title.Height = 34;
                group.Controls.Add(title);

                var optionsFlow = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = true,
                    AutoScroll = true,
                    BackColor = Color.White,
                    Padding = new Padding(2, 8, 2, 2),
                    Margin = Padding.Empty
                };
                var available = line.AvailableRooms
                    .Where(x => x.IsAvailable && string.Equals(x.RoomType, line.RoomType, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(x.RoomPool, "THEO_NGAY", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (available.Count == 0)
                {
                    var empty = MakeLabel("Hiện chưa có phòng trống thực tế đúng loại. Vui lòng chờ hoặc liên hệ quầy lễ tân.", 10.5F, Danger, false);
                    empty.Dock = DockStyle.Fill;
                    empty.TextAlign = ContentAlignment.MiddleCenter;
                    optionsFlow.Controls.Add(empty);
                }
                else
                {
                    if (!_selectedRooms.ContainsKey(line.DetailId) && !string.IsNullOrWhiteSpace(line.AssignedRoomNumber))
                    {
                        AvailableRoomInfo? preferred = available.FirstOrDefault(x => string.Equals(x.RoomNumber, line.AssignedRoomNumber, StringComparison.OrdinalIgnoreCase));
                        if (preferred != null)
                            _selectedRooms[line.DetailId] = preferred;
                    }

                    foreach (AvailableRoomInfo room in available)
                    {
                        bool selected = _selectedRooms.TryGetValue(line.DetailId, out AvailableRoomInfo? chosen)
                            && string.Equals(chosen.RoomNumber, room.RoomNumber, StringComparison.OrdinalIgnoreCase);
                        var card = BuildAvailableRoomCard(line, room, selected, string.Equals(room.RoomNumber, line.AssignedRoomNumber, StringComparison.OrdinalIgnoreCase));
                        optionsFlow.Controls.Add(card);
                    }
                }

                if (!string.IsNullOrWhiteSpace(line.AssignedRoomNumber)
                    && !available.Any(x => string.Equals(x.RoomNumber, line.AssignedRoomNumber, StringComparison.OrdinalIgnoreCase)))
                {
                    var unavailableNote = MakeLabel($"Phòng đã gán trước ({line.AssignedRoomNumber}) hiện chưa sẵn sàng. Vui lòng chọn phòng khác cùng loại hoặc liên hệ lễ tân.", 9.1F, Danger, false);
                    unavailableNote.Dock = DockStyle.Bottom;
                    unavailableNote.Height = 36;
                    unavailableNote.Padding = new Padding(4, 2, 4, 2);
                    group.Controls.Add(unavailableNote);
                }
                group.Controls.Add(optionsFlow);
                flow.Controls.Add(group);
            }
            host.Controls.Add(flow);
        }

        private Control BuildAvailableRoomCard(PrebookedRoomLineInfo line, AvailableRoomInfo room, bool selected, bool preferred)
        {
            var card = new Panel
            {
                Width = 250,
                Height = 286,
                BackColor = selected ? PaleBlue : Color.White,
                Margin = new Padding(5),
                Cursor = Cursors.Hand,
                Tag = room
            };
            card.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(selected ? Navy : Border, selected ? 2F : 1F);
                using var path = RoundedRectangle(new Rectangle(1, 1, card.Width - 3, card.Height - 3), 12);
                e.Graphics.DrawPath(pen, path);
            };

            var image = new PictureBox
            {
                Dock = DockStyle.Top,
                Height = 150,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = PaleBlue,
                Image = GetRoomImage(room.RoomType),
                Cursor = Cursors.Hand
            };
            var info = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(8, 4, 8, 4), Cursor = Cursors.Hand };
            var roomName = MakeLabel("Phòng " + room.RoomNumber, 17F, NavyDark, true);
            roomName.Dock = DockStyle.Top;
            roomName.Height = 34;
            roomName.TextAlign = ContentAlignment.MiddleCenter;
            var floor = MakeLabel(room.RoomType + "  •  " + room.Floor, 9.5F, Muted, false);
            floor.Dock = DockStyle.Top;
            floor.Height = 26;
            floor.TextAlign = ContentAlignment.MiddleCenter;
            var state = MakeLabel("●  Còn trống thực tế", 9.5F, Green, true);
            state.Dock = DockStyle.Top;
            state.Height = 28;
            state.TextAlign = ContentAlignment.MiddleCenter;
            var badge = MakeLabel(preferred ? "Phòng đã gán – ưu tiên" : "Đúng loại phòng đã đặt", 8.8F, preferred ? Navy : Muted, false);
            badge.Dock = DockStyle.Bottom;
            badge.Height = 24;
            badge.TextAlign = ContentAlignment.MiddleCenter;
            info.Controls.Add(badge);
            info.Controls.Add(state);
            info.Controls.Add(floor);
            info.Controls.Add(roomName);
            card.Controls.Add(info);
            card.Controls.Add(image);

            AttachClick(card, (_, _) => SelectRoomForLine(line, room));
            return card;
        }

        private void SelectRoomForLine(PrebookedRoomLineInfo line, AvailableRoomInfo room)
        {
            bool alreadySelected = _selectedRooms.TryGetValue(line.DetailId, out AvailableRoomInfo? existing)
                && string.Equals(existing.RoomNumber, room.RoomNumber, StringComparison.OrdinalIgnoreCase);
            if (alreadySelected)
                _selectedRooms.Remove(line.DetailId);
            else
            {
                bool usedByAnotherLine = _selectedRooms.Any(pair => pair.Key != line.DetailId
                    && string.Equals(pair.Value.RoomNumber, room.RoomNumber, StringComparison.OrdinalIgnoreCase));
                if (usedByAnotherLine)
                {
                    MessageBox.Show("Một phòng vật lý không thể được chọn cho hai dòng đặt phòng.", "Phòng đã được chọn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _selectedRooms[line.DetailId] = room;
            }
            ShowChooseRoomPage();
        }

        private bool AreAllRoomLinesSelected()
        {
            return _reservation != null
                && _reservation.RoomLines.Count > 0
                && _reservation.RoomLines.All(x => _selectedRooms.ContainsKey(x.DetailId));
        }

        private void ConfirmRoomSelection()
        {
            if (!AreAllRoomLinesSelected())
            {
                MessageBox.Show("Vui lòng chọn đủ một phòng còn trống cho mỗi dòng phòng đã đặt.", "Chưa chọn đủ phòng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ShowConfirmCheckInPage();
        }

        // -----------------------------------------------------------------
        // STEP 3 – CONFIRM CHECK-IN
        // -----------------------------------------------------------------
        private void ShowConfirmCheckInPage()
        {
            if (_reservation == null)
                return;

            var page = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Page,
                Padding = new Padding(24, 14, 24, 12),
                Margin = Padding.Empty
            };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70F));
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Page, Padding = new Padding(0, 0, 18, 0), Margin = Padding.Empty };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 78F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 66F));
            left.Controls.Add(BuildPageHeading("Xác nhận thông tin và check-in", "Vui lòng kiểm tra phòng nhận và xác nhận khách thực tế lưu trú."), 0, 0);

            _guestListHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Page, Margin = Padding.Empty };
            BuildGuestInputGroups(_guestListHost);
            left.Controls.Add(_guestListHost, 0, 1);

            _checkInButton = CreatePrimaryButton("Xác nhận check-in   →", SubmitCheckIn);
            left.Controls.Add(BuildActionBar(
                CreateOutlineButton("‹   Quay lại", () => ShowChooseRoomPage()),
                _checkInButton), 0, 2);

            page.Controls.Add(left, 0, 0);
            page.Controls.Add(BuildReservationSummaryPanel("TÓM TẮT CHECK-IN", false), 1, 0);
            SetPage(page, PageState.ConfirmCheckIn);
        }

        private void BuildGuestInputGroups(Control host)
        {
            var scroll = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Page,
                Padding = new Padding(0, 0, 8, 8),
                Margin = Padding.Empty
            };
            scroll.SizeChanged += (_, _) =>
            {
                foreach (Control child in scroll.Controls)
                    child.Width = Math.Max(500, scroll.ClientSize.Width - 20);
            };

            var bookerCard = CreateBorderCard();
            bookerCard.Height = 138;
            bookerCard.Width = Math.Max(520, host.ClientSize.Width - 24);
            var bookerTitle = BuildDarkSectionTitle("THÔNG TIN NGƯỜI ĐẶT ĐÃ XÁC THỰC");
            bookerTitle.Dock = DockStyle.Top;
            bookerTitle.Height = 38;
            var bookerDetails = MakeLabel(
                $"{_reservation!.BookerName}   •   {_reservation.PhoneNumber}\n{_reservation.DocumentType}: {_reservation.DocumentNumber}",
                10.2F, NavyDark, false);
            bookerDetails.Dock = DockStyle.Fill;
            bookerDetails.Padding = new Padding(16, 10, 12, 8);
            bookerDetails.TextAlign = ContentAlignment.MiddleLeft;
            bookerCard.Controls.Add(bookerDetails);
            bookerCard.Controls.Add(bookerTitle);
            scroll.Controls.Add(bookerCard);

            foreach (PrebookedRoomLineInfo line in _reservation.RoomLines)
            {
                AvailableRoomInfo room = _selectedRooms[line.DetailId];
                var group = new TableLayoutPanel
                {
                    Width = Math.Max(520, host.ClientSize.Width - 24),
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 1,
                    RowCount = 3,
                    BackColor = Color.White,
                    Padding = new Padding(12),
                    Margin = new Padding(0, 0, 0, 12)
                };
                group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                group.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
                group.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                group.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));

                var title = MakeLabel($"PHÒNG {room.RoomNumber}  •  {line.RoomType}", 12F, NavyDark, true);
                title.Dock = DockStyle.Fill;
                group.Controls.Add(title, 0, 0);

                var guestFlow = new FlowLayoutPanel
                {
                    Name = "guestRows_" + line.DetailId,
                    Dock = DockStyle.Fill,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    BackColor = Color.White,
                    Margin = Padding.Empty
                };

                var rows = new List<GuestRowControls>();
                _guestRows[line.DetailId] = rows;
                AddGuestRow(guestFlow, rows, isPrimary: true);
                group.Controls.Add(guestFlow, 0, 1);

                var addGuest = CreateOutlineButton("＋  Thêm khách lưu trú", () => AddGuestRow(guestFlow, rows, isPrimary: false));
                addGuest.Width = 205;
                addGuest.Height = 34;
                addGuest.Anchor = AnchorStyles.Left;
                group.Controls.Add(addGuest, 0, 2);
                scroll.Controls.Add(group);
            }

            var note = MakeLabel("Họ tên khách lưu trú là bắt buộc. Giấy tờ của khách đi cùng không bắt buộc; nếu nhập phải có cả loại và số giấy tờ.", 9.3F, Muted, false);
            note.MaximumSize = new Size(Math.Max(400, host.ClientSize.Width - 30), 0);
            note.AutoSize = true;
            note.Padding = new Padding(6, 4, 4, 8);
            scroll.Controls.Add(note);
            host.Controls.Add(scroll);
        }

        private void AddGuestRow(FlowLayoutPanel host, List<GuestRowControls> rows, bool isPrimary)
        {
            var row = new Panel
            {
                Width = Math.Max(470, host.ClientSize.Width - 24),
                Height = 56,
                BackColor = Color.White,
                Margin = new Padding(0, 2, 0, 2)
            };
            var name = CreateTextBox(isPrimary ? "Họ và tên khách lưu trú" : "Họ và tên khách đi cùng");
            name.Width = 180;
            name.Location = new Point(0, 8);
            var docType = CreateComboBox("CCCD", "Hộ chiếu");
            docType.Width = 105;
            docType.Location = new Point(188, 8);
            docType.SelectedIndex = -1;
            var docNumber = CreateTextBox("Số giấy tờ (không bắt buộc)");
            docNumber.Width = 150;
            docNumber.Location = new Point(300, 8);
            var remove = CreateSmallButton("×", () =>
            {
                rows.RemoveAll(x => ReferenceEquals(x.Container, row));
                host.Controls.Remove(row);
                row.Dispose();
            });
            remove.Width = 34;
            remove.Height = 34;
            remove.Visible = !isPrimary;

            row.Controls.Add(name);
            row.Controls.Add(docType);
            row.Controls.Add(docNumber);
            if (!isPrimary)
                row.Controls.Add(remove);

            void ResizeGuestRow()
            {
                int rowWidth = Math.Max(470, host.ClientSize.Width - 20);
                row.Width = rowWidth;
                int left = 0;
                int gap = 8;
                int removeWidth = isPrimary ? 0 : 34;
                int availableWidth = Math.Max(470, rowWidth - (isPrimary ? 0 : removeWidth + gap));
                int nameWidth = Math.Max(165, (int)(availableWidth * 0.39));
                int typeWidth = 108;
                int numberWidth = Math.Max(145, availableWidth - nameWidth - typeWidth - gap * 2);

                name.SetBounds(left, 8, nameWidth, 34);
                docType.SetBounds(nameWidth + gap, 8, typeWidth, 34);
                docNumber.SetBounds(nameWidth + gap + typeWidth + gap, 8, numberWidth, 34);
                if (!isPrimary)
                    remove.SetBounds(rowWidth - removeWidth, 8, removeWidth, 34);
            }

            host.SizeChanged += (_, _) => ResizeGuestRow();
            row.SizeChanged += (_, _) => ResizeGuestRow();
            ResizeGuestRow();
            rows.Add(new GuestRowControls(row, name, docType, docNumber));
            host.Controls.Add(row);
        }

        private void SubmitCheckIn()
        {
            if (_reservation == null || !AreAllRoomLinesSelected())
                return;

            var guestsByRoom = new Dictionary<int, IReadOnlyList<CheckInGuestInfo>>();
            foreach (PrebookedRoomLineInfo line in _reservation.RoomLines)
            {
                if (!_guestRows.TryGetValue(line.DetailId, out List<GuestRowControls>? rows) || rows.Count == 0)
                {
                    MessageBox.Show($"Vui lòng nhập ít nhất một khách lưu trú cho phòng {line.RoomType}.", "Thiếu thông tin khách", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var guests = new List<CheckInGuestInfo>();
                foreach (GuestRowControls row in rows)
                {
                    string fullName = row.NameInput.Text.Trim();
                    string docType = Convert.ToString(row.DocumentTypeInput.SelectedItem) ?? string.Empty;
                    string docNumber = row.DocumentNumberInput.Text.Trim();
                    if (fullName.Length == 0)
                    {
                        MessageBox.Show("Họ tên của từng khách lưu trú không được để trống.", "Thiếu họ tên", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        row.NameInput.Focus();
                        return;
                    }
                    if ((docType.Length == 0) != (docNumber.Length == 0))
                    {
                        MessageBox.Show("Nếu nhập giấy tờ cho khách đi cùng, vui lòng nhập cả loại và số giấy tờ.", "Thông tin giấy tờ chưa đầy đủ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (docType == "CCCD" && docNumber.Length > 0 && !Regex.IsMatch(docNumber, @"^\d{12}$"))
                    {
                        MessageBox.Show("Số CCCD phải gồm đúng 12 chữ số.", "Giấy tờ không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (docType == "Hộ chiếu" && docNumber.Length > 0 && !Regex.IsMatch(docNumber, @"^[A-Za-z0-9]{6,12}$"))
                    {
                        MessageBox.Show("Số hộ chiếu phải gồm 6–12 ký tự chữ và số.", "Giấy tờ không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    guests.Add(new CheckInGuestInfo(fullName, docType.Length == 0 ? null : docType, docNumber.Length == 0 ? null : docNumber));
                }
                guestsByRoom[line.DetailId] = guests;
            }

            var args = new CheckInRequestedEventArgs(_reservation, _selectedRooms, guestsByRoom);
            if (CheckInRequested != null)
            {
                CheckInRequested.Invoke(this, args);
                return; // Lớp nghiệp vụ sẽ gọi CompleteCheckIn hoặc RejectCheckIn.
            }

            // Chế độ minh họa: hiển thị kết quả thiết kế, không ghi SQLite.
            ShowSuccessPage(isSimulation: true);
        }

        private void ShowSuccessPage(bool isSimulation)
        {
            var page = new Panel { Dock = DockStyle.Fill, BackColor = Page, Padding = new Padding(30) };
            var center = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Page,
                Padding = new Padding(30, 22, 30, 18)
            };
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 24F));
            center.RowStyles.Add(new RowStyle(SizeType.Absolute, 84F));
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));

            var iconHost = new Panel { Dock = DockStyle.Fill, BackColor = Page };
            iconHost.Paint += (_, e) =>
            {
                int size = Math.Min(108, Math.Min(iconHost.ClientSize.Width, iconHost.ClientSize.Height) - 8);
                size = Math.Max(64, size);
                var rect = new Rectangle((iconHost.ClientSize.Width - size) / 2, (iconHost.ClientSize.Height - size) / 2, size, size);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var fill = new SolidBrush(PaleGreen);
                using var pen = new Pen(Green, 3F);
                e.Graphics.FillEllipse(fill, rect);
                e.Graphics.DrawEllipse(pen, rect);
                using var font = new Font(UiFont, 42F, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics, "✓", font, rect, Green, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
            center.Controls.Add(iconHost, 0, 0);

            var title = MakeLabel("Check-in thành công!", 25F, NavyDark, true);
            title.Font = new Font(BrandFont, 25F, FontStyle.Bold);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleCenter;
            center.Controls.Add(title, 0, 1);

            var message = MakeLabel("Bạn đã check-in thành công, vui lòng gặp nhân viên để nhận chìa khóa phòng nhé.", 14F, Navy, false);
            message.Dock = DockStyle.Fill;
            message.TextAlign = ContentAlignment.TopCenter;
            message.Padding = new Padding(20, 8, 20, 10);
            center.Controls.Add(message, 0, 2);

            var bottom = new Panel { Dock = DockStyle.Fill, BackColor = Page };
            var bookingText = MakeLabel(
                _reservation == null ? string.Empty : $"Mã đặt phòng: {_reservation.BookingCode}    •    Phòng: {string.Join(", ", _selectedRooms.Values.Select(x => x.RoomNumber))}",
                10.5F, Muted, false);
            bookingText.Dock = DockStyle.Top;
            bookingText.Height = 35;
            bookingText.TextAlign = ContentAlignment.MiddleCenter;
            bottom.Controls.Add(bookingText);

            if (isSimulation || (_reservation?.IsDemoData ?? false))
            {
                var simulationNote = MakeLabel("Đây là kết quả minh họa giao diện; chưa ghi nhận check-in vào SQLite.", 9.2F, Muted, false);
                simulationNote.Dock = DockStyle.Top;
                simulationNote.Height = 28;
                simulationNote.TextAlign = ContentAlignment.MiddleCenter;
                bottom.Controls.Add(simulationNote);
            }

            var homeButton = CreatePrimaryButton("Về màn hình chính", () => ReturnHomeRequested?.Invoke(this, EventArgs.Empty));
            homeButton.Dock = DockStyle.None;
            homeButton.Size = new Size(250, 48);
            homeButton.Anchor = AnchorStyles.Top;
            homeButton.Location = new Point(Math.Max(0, (bottom.ClientSize.Width - homeButton.Width) / 2), 75);
            bottom.Resize += (_, _) => homeButton.Left = Math.Max(0, (bottom.ClientSize.Width - homeButton.Width) / 2);
            bottom.Controls.Add(homeButton);
            center.Controls.Add(bottom, 0, 3);
            page.Controls.Add(center);
            SetPage(page, PageState.Success);
        }

        // -----------------------------------------------------------------
        // SUMMARY / SHARED UI HELPERS
        // -----------------------------------------------------------------
        private Control BuildReservationSummaryPanel(string title, bool showInstruction)
        {
            var card = CreateBorderCard();
            card.Padding = new Padding(10);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 9, BackColor = Color.White, Margin = Padding.Empty };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 174F));
            for (int i = 0; i < 6; i++) layout.RowStyles.Add(new RowStyle(SizeType.Percent, 9F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));
            layout.Controls.Add(BuildDarkSectionTitle(title), 0, 0);

            string firstRoomType = _reservation!.RoomLines.First().RoomType;
            var image = BuildPreviewImage(firstRoomType);
            image.Margin = new Padding(0, 0, 0, 6);
            layout.Controls.Add(image, 0, 1);

            _summaryBookingCode = CreateSummaryLine("▣", "Mã đặt phòng", _reservation.BookingCode);
            _summaryRoomType = CreateSummaryLine("▤", "Loại phòng", string.Join(", ", _reservation.RoomLines.Select(x => x.RoomType).Distinct()));
            _summaryRoomNumbers = CreateSummaryLine("▣", "Phòng đã chọn", _selectedRooms.Count == 0 ? "Chưa chọn" : string.Join(", ", _selectedRooms.Values.Select(x => x.RoomNumber)));
            _summaryCheckIn = CreateSummaryLine("▦", "Nhận phòng", _reservation.CheckInAt.ToString("HH:mm, dd/MM/yyyy"));
            _summaryCheckOut = CreateSummaryLine("▦", "Trả phòng dự kiến", _reservation.ExpectedCheckOutAt.ToString("HH:mm, dd/MM/yyyy"));
            _summaryDeposit = CreateSummaryLine("✓", "Tiền cọc đã thanh toán", _reservation.DepositPaid.ToString("N0") + "đ");
            layout.Controls.Add(_summaryBookingCode, 0, 2);
            layout.Controls.Add(_summaryRoomType, 0, 3);
            layout.Controls.Add(_summaryRoomNumbers, 0, 4);
            layout.Controls.Add(_summaryCheckIn, 0, 5);
            layout.Controls.Add(_summaryCheckOut, 0, 6);
            layout.Controls.Add(_summaryDeposit, 0, 7);

            var info = new Panel { Dock = DockStyle.Fill, BackColor = PaleBlue, Padding = new Padding(10) };
            var infoText = MakeLabel(showInstruction
                ? "Vui lòng chọn phòng trống đúng loại đã đặt. Phòng được gán trước sẽ được ưu tiên nếu vẫn sẵn sàng."
                : "Vui lòng kiểm tra lại thông tin phòng và khách lưu trú trước khi xác nhận check-in.", 9.2F, Navy, false);
            infoText.Dock = DockStyle.Fill;
            info.Controls.Add(infoText);
            layout.Controls.Add(info, 0, 8);
            card.Controls.Add(layout);
            return card;
        }

        private Control BuildPreviewImage(string roomType)
        {
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = PaleBlue };
            var picture = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = PaleBlue,
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = GetRoomImage(roomType)
            };
            panel.Controls.Add(picture);
            return panel;
        }

        private Control CreateSummaryLine(string icon, string caption, string value)
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = new Padding(4, 0, 4, 0)
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));

            var captionLabel = MakeLabel(icon + "   " + caption, 9.1F, Muted, false);
            captionLabel.Dock = DockStyle.Fill;
            captionLabel.TextAlign = ContentAlignment.MiddleLeft;
            captionLabel.AutoEllipsis = true;

            var valueLabel = MakeLabel(value, 9.2F, NavyDark, true);
            valueLabel.Dock = DockStyle.Fill;
            valueLabel.TextAlign = ContentAlignment.MiddleRight;
            valueLabel.AutoEllipsis = true;

            row.Controls.Add(captionLabel, 0, 0);
            row.Controls.Add(valueLabel, 1, 0);
            var wrapper = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = Padding.Empty };
            wrapper.Controls.Add(row);
            wrapper.Paint += (_, e) =>
            {
                using var pen = new Pen(Border, 1F);
                e.Graphics.DrawLine(pen, 0, wrapper.ClientSize.Height - 1, wrapper.ClientSize.Width, wrapper.ClientSize.Height - 1);
            };
            return wrapper;
        }

        private Control BuildPageHeading(string title, string subtitle)
        {
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = Page, Margin = Padding.Empty };
            var heading = MakeLabel(title, 22F, NavyDark, true);
            heading.Font = new Font(BrandFont, 22F, FontStyle.Bold);
            heading.Dock = DockStyle.Top;
            heading.Height = 42;
            var sub = MakeLabel(subtitle, 10.8F, Navy, false);
            sub.Dock = DockStyle.Fill;
            sub.TextAlign = ContentAlignment.MiddleLeft;
            panel.Controls.Add(sub);
            panel.Controls.Add(heading);
            return panel;
        }

        private Control BuildFieldRow(string caption, Control input, bool required)
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White, Margin = Padding.Empty };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 69F));
            var label = MakeLabel(caption + (required ? "  *" : string.Empty), 10.2F, NavyDark, false);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            input.Dock = DockStyle.Fill;
            input.Margin = new Padding(3, 4, 0, 4);
            row.Controls.Add(label, 0, 0);
            row.Controls.Add(input, 1, 0);
            return row;
        }

        private Panel BuildActionBar(Control back, Control next)
        {
            var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Page, Margin = Padding.Empty };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
            back.Anchor = AnchorStyles.Left;
            next.Anchor = AnchorStyles.Right;
            back.Margin = new Padding(0, 5, 0, 5);
            next.Margin = new Padding(5, 5, 0, 5);
            bar.Controls.Add(back, 0, 0);
            bar.Controls.Add(next, 1, 0);
            return bar;
        }

        private static Panel CreateBorderCard()
        {
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = Padding.Empty, Padding = Padding.Empty };
            panel.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(Border, 1F);
                using var path = RoundedRectangle(new Rectangle(0, 0, Math.Max(1, panel.Width - 1), Math.Max(1, panel.Height - 1)), 11);
                e.Graphics.DrawPath(pen, path);
            };
            return panel;
        }

        private static Control BuildDarkSectionTitle(string text)
        {
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = Navy, Padding = new Padding(14, 0, 8, 0), Margin = Padding.Empty };
            var label = MakeLabel(text, 12.5F, Color.White, true);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            panel.Controls.Add(label);
            return panel;
        }

        private static Control BuildStepDescription(int number, string text)
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White, Margin = new Padding(2, 3, 2, 3) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            var circle = MakeLabel(number.ToString(), 13F, Navy, true);
            circle.BackColor = PaleBlue;
            circle.TextAlign = ContentAlignment.MiddleCenter;
            circle.Dock = DockStyle.Fill;
            var label = MakeLabel(text, 9.4F, NavyDark, false);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Padding = new Padding(8, 2, 2, 2);
            row.Controls.Add(circle, 0, 0);
            row.Controls.Add(label, 1, 0);
            return row;
        }

        private static TextBox CreateTextBox(string placeholder)
        {
            return new TextBox
            {
                PlaceholderText = placeholder,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font(UiFont, 10F, FontStyle.Regular),
                ForeColor = NavyDark,
                BackColor = Color.White,
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 4, 0, 4)
            };
        }

        private static ComboBox CreateComboBox(params string[] items)
        {
            var combo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font(UiFont, 10F, FontStyle.Regular),
                ForeColor = NavyDark,
                BackColor = Color.White,
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 4, 0, 4)
            };
            combo.Items.AddRange(items);
            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;
            return combo;
        }

        private static Label MakeLabel(string text, float size, Color color, bool bold)
        {
            return new Label
            {
                Text = text,
                Font = new Font(UiFont, size, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = color,
                BackColor = Color.Transparent,
                AutoSize = false,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
        }

        private static Button CreatePrimaryButton(string text, Action action)
        {
            var button = new Button
            {
                Text = text,
                Dock = DockStyle.Fill,
                BackColor = NavyDark,
                ForeColor = Color.White,
                Font = new Font(BrandFont, 13.5F, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Height = 48,
                UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) => action();
            return button;
        }

        private static Button CreateOutlineButton(string text, Action action)
        {
            var button = new Button
            {
                Text = text,
                Size = new Size(210, 48),
                BackColor = Color.White,
                ForeColor = NavyDark,
                Font = new Font(BrandFont, 12F, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderColor = Navy;
            button.FlatAppearance.BorderSize = 1;
            button.Click += (_, _) => action();
            return button;
        }

        private static Button CreateSmallButton(string text, Action action)
        {
            var button = new Button { Text = text, BackColor = PaleBlue, ForeColor = Navy, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) => action();
            return button;
        }

        private Image? GetRoomImage(string roomType)
        {
            return _roomImages.TryGetValue(roomType, out Image? image) ? image : null;
        }

        private static void AttachClick(Control parent, EventHandler handler)
        {
            parent.Click += handler;
            foreach (Control child in parent.Controls)
                AttachClick(child, handler);
        }

        private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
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

        private sealed class GuestRowControls
        {
            public Control Container { get; }
            public TextBox NameInput { get; }
            public ComboBox DocumentTypeInput { get; }
            public TextBox DocumentNumberInput { get; }

            public GuestRowControls(Control container, TextBox nameInput, ComboBox documentTypeInput, TextBox documentNumberInput)
            {
                Container = container;
                NameInput = nameInput;
                DocumentTypeInput = documentTypeInput;
                DocumentNumberInput = documentNumberInput;
            }
        }
    }
}
