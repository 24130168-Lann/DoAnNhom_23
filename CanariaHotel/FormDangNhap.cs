using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CanariaHotel
{
    /// <summary>
    /// Màn hình Đội ngũ Canaria. Đây là UserControl được hiển thị trong
    /// cửa sổ chính, không mở thêm một cửa sổ Windows.
    /// Chức năng xác thực/lưu đăng ký sẽ được nối với SQLite ở phần nghiệp vụ.
    /// </summary>
    public sealed class FormDangNhap : UserControl
    {
        private static readonly Color Navy = ColorTranslator.FromHtml("#183653");
        private static readonly Color Muted = ColorTranslator.FromHtml("#687A91");
        private static readonly Color Border = ColorTranslator.FromHtml("#D9E3EF");
        private static readonly Color Page = ColorTranslator.FromHtml("#F4F7FB");
        private static readonly Color PaleBlue = ColorTranslator.FromHtml("#E8EEF6");
        private const string UiFont = "Segoe UI";
        private const string BrandFont = "Palatino Linotype";

        private Image? _logoImage;
        private Image? _bannerImage;
        private Panel _accountCard = null!;

        private TextBox _loginUsername = null!;
        private TextBox _loginPassword = null!;
        private CheckBox _showLoginPassword = null!;
        private Label _loginMessage = null!;

        private TextBox _registerName = null!;
        private TextBox _registerEmail = null!;
        private TextBox _registerUsername = null!;
        private TextBox _registerPassword = null!;
        private TextBox _registerConfirmPassword = null!;
        private Label _registerMessage = null!;

        public event EventHandler? BackRequested;
        public event EventHandler<LoginRequestedEventArgs>? LoginRequested;
        public event EventHandler<RegistrationRequestedEventArgs>? RegistrationRequested;

        public FormDangNhap()
        {
            Dock = DockStyle.Fill;
            BackColor = Page;
            Font = new Font(UiFont, 10F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Inherit;
            DoubleBuffered = true;

            LoadAssets();
            BuildInterface();
            ShowLoginView();
        }

        private void LoadAssets()
        {
            _logoImage = LoadAsset("logoca-crop.png") ?? LoadAsset("logoca.jpg");
            _bannerImage = LoadAsset("sanhkhachsan-banner.jpg") ?? LoadAsset("sanhkhachsan.jpg");
        }

        private static Image? LoadAsset(string fileName)
        {
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(baseDirectory, "Assets", fileName),
                Path.Combine(Environment.CurrentDirectory, "Assets", fileName)
            };

            foreach (string path in candidates)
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
                    // Thử vị trí tiếp theo nếu ảnh đang không đọc được.
                }
                catch (ArgumentException)
                {
                    // Thử vị trí tiếp theo nếu file không phải ảnh hợp lệ.
                }
            }

            return null;
        }

        private void BuildInterface()
        {
            var root = new TableLayoutPanel
            {
                Name = "pnlStaffLoginRoot",
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Page,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, CanariaScreenChrome.HeaderHeight));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, CanariaScreenChrome.FooterHeight));

            root.Controls.Add(CanariaScreenChrome.BuildHeader(_logoImage, _bannerImage), 0, 0);
            root.Controls.Add(BuildMainContent(), 0, 1);
            root.Controls.Add(CanariaScreenChrome.BuildFooter(Page), 0, 2);
            Controls.Add(root);
        }

        private Control BuildMainContent()
        {
            var host = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Page,
                Padding = new Padding(42, 22, 42, 22)
            };

            var columns = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Page,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43F));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57F));
            columns.Controls.Add(BuildIntroPanel(), 0, 0);

            _accountCard = new Panel
            {
                Name = "pnlAccountCard",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(34, 26, 34, 24),
                Margin = new Padding(14, 0, 8, 0)
            };
            _accountCard.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var pen = new Pen(Border, 1.2F);
                e.Graphics.DrawRectangle(pen, 0, 0, _accountCard.Width - 1, _accountCard.Height - 1);
            };
            columns.Controls.Add(_accountCard, 1, 0);

            host.Controls.Add(columns);
            return host;
        }

        private Control BuildIntroPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Page,
                Padding = new Padding(18, 18, 36, 16)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                BackColor = Page,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 18F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 84F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

            var title = MakeLabel("Đội ngũ Canaria", 27F, Navy, true);
            title.Font = new Font(BrandFont, 27F, FontStyle.Bold);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleLeft;

            var subtitle = MakeLabel("Khu vực dành cho Chủ khách sạn và Nhân viên.", 10.8F, Muted, false);
            subtitle.Dock = DockStyle.Fill;
            subtitle.TextAlign = ContentAlignment.MiddleLeft;

            var accent = new Panel
            {
                BackColor = ColorTranslator.FromHtml("#AABBCD"),
                Size = new Size(88, 3),
                Anchor = AnchorStyles.Left | AnchorStyles.Top,
                Margin = Padding.Empty
            };

            var description = MakeLabel(
                "Đăng nhập bằng tài khoản được cấp để truy cập các chức năng quản lý khách sạn. Quyền Chủ hoặc Nhân viên sẽ được xác định theo tài khoản.",
                10.8F,
                Muted,
                false);
            description.Dock = DockStyle.Fill;
            description.TextAlign = ContentAlignment.TopLeft;
            description.Padding = new Padding(0, 8, 18, 0);

            var note = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PaleBlue,
                Padding = new Padding(16),
                Margin = new Padding(0, 8, 16, 0)
            };
            var noteText = MakeLabel(
                "Lưu ý: Không tự chọn vai trò Chủ/Nhân viên trên màn hình này. Hệ thống sẽ nhận diện quyền sau khi xác thực tài khoản.",
                9.8F,
                Navy,
                false);
            noteText.Dock = DockStyle.Fill;
            noteText.TextAlign = ContentAlignment.MiddleLeft;
            note.Controls.Add(noteText);

            var back = new LinkLabel
            {
                Text = "←  Quay lại trang chủ",
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 10.5F, FontStyle.Regular),
                LinkColor = Navy,
                ActiveLinkColor = ColorTranslator.FromHtml("#47698F"),
                VisitedLinkColor = Navy,
                LinkBehavior = LinkBehavior.HoverUnderline,
                BackColor = Color.Transparent,
                UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand
            };
            back.LinkClicked += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(subtitle, 0, 1);
            layout.Controls.Add(accent, 0, 2);
            layout.Controls.Add(description, 0, 3);
            layout.Controls.Add(note, 0, 4);
            layout.Controls.Add(back, 0, 5);
            panel.Controls.Add(layout);
            return panel;
        }

        private void ShowLoginView()
        {
            _accountCard.SuspendLayout();
            _accountCard.Controls.Clear();

            var layout = CreateCardLayout(10);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var title = MakeLabel("Đăng nhập hệ thống", 22F, Navy, true);
            title.Font = new Font(BrandFont, 22F, FontStyle.Bold);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleLeft;

            var subtitle = MakeLabel("Dành cho Chủ khách sạn và Nhân viên", 10.2F, Muted, false);
            subtitle.Dock = DockStyle.Fill;
            subtitle.TextAlign = ContentAlignment.MiddleLeft;

            var usernameLabel = MakeFieldLabel("Tên đăng nhập");
            _loginUsername = MakeTextBox("Nhập tên đăng nhập");
            var passwordLabel = MakeFieldLabel("Mật khẩu");
            _loginPassword = MakeTextBox("Nhập mật khẩu");
            _loginPassword.UseSystemPasswordChar = true;

            _showLoginPassword = new CheckBox
            {
                Text = "Hiển thị mật khẩu",
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 9.2F, FontStyle.Regular),
                ForeColor = Muted,
                BackColor = Color.White,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            _showLoginPassword.CheckedChanged += (_, _) =>
                _loginPassword.UseSystemPasswordChar = !_showLoginPassword.Checked;

            _loginMessage = MakeLabel(" ", 9.2F, ColorTranslator.FromHtml("#A33D3D"), false);
            _loginMessage.Dock = DockStyle.Fill;
            _loginMessage.TextAlign = ContentAlignment.MiddleLeft;

            var loginButton = MakePrimaryButton("ĐĂNG NHẬP");
            loginButton.Click += (_, _) => SubmitLogin();

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White,
                Padding = new Padding(0, 6, 0, 0),
                Margin = Padding.Empty
            };
            var question = MakeLabel("Chưa có tài khoản?", 9.6F, Muted, false);
            question.AutoSize = true;
            question.Margin = new Padding(0, 4, 5, 0);
            var registerLink = MakeLink("Đăng ký / Gửi yêu cầu cấp tài khoản");
            registerLink.AutoSize = true;
            registerLink.LinkClicked += (_, _) => ShowRegistrationView();
            bottom.Controls.Add(question);
            bottom.Controls.Add(registerLink);

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(subtitle, 0, 1);
            layout.Controls.Add(usernameLabel, 0, 2);
            layout.Controls.Add(WrapInput(_loginUsername), 0, 3);
            layout.Controls.Add(passwordLabel, 0, 4);
            layout.Controls.Add(WrapInput(_loginPassword), 0, 5);
            layout.Controls.Add(_showLoginPassword, 0, 6);
            layout.Controls.Add(_loginMessage, 0, 7);
            layout.Controls.Add(loginButton, 0, 8);
            layout.Controls.Add(bottom, 0, 9);

            _accountCard.Controls.Add(layout);
            _accountCard.ResumeLayout(true);
            _loginUsername.Focus();
        }

        private void ShowRegistrationView()
        {
            _accountCard.SuspendLayout();
            _accountCard.Controls.Clear();

            var layout = CreateCardLayout(12);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 25F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 25F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 25F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 25F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 116F));

            var title = MakeLabel("Đăng ký tài khoản", 21F, Navy, true);
            title.Font = new Font(BrandFont, 21F, FontStyle.Bold);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.MiddleLeft;
            var subtitle = MakeLabel("Gửi yêu cầu tạo tài khoản cho đội ngũ Canaria.", 9.8F, Muted, false);
            subtitle.Dock = DockStyle.Fill;
            subtitle.TextAlign = ContentAlignment.MiddleLeft;

            _registerName = MakeTextBox("Nhập họ và tên");
            _registerEmail = MakeTextBox("Nhập email liên hệ");
            _registerUsername = MakeTextBox("Tạo tên đăng nhập");
            _registerPassword = MakeTextBox("Tạo mật khẩu");
            _registerPassword.UseSystemPasswordChar = true;
            _registerConfirmPassword = MakeTextBox("Nhập lại mật khẩu");
            _registerConfirmPassword.UseSystemPasswordChar = true;

            _registerMessage = MakeLabel(" ", 8.8F, ColorTranslator.FromHtml("#A33D3D"), false);
            _registerMessage.Dock = DockStyle.None;
            _registerMessage.TextAlign = ContentAlignment.MiddleLeft;

            var submit = MakePrimaryButton("GỬI YÊU CẦU ĐĂNG KÝ");
            submit.Dock = DockStyle.None;
            submit.Click += (_, _) => SubmitRegistration();

            var back = MakeLink("←  Quay lại đăng nhập");
            back.Dock = DockStyle.None;
            back.AutoSize = true;
            back.LinkClicked += (_, _) => ShowLoginView();

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(subtitle, 0, 1);
            AddField(layout, 2, "Họ và tên", _registerName);
            AddField(layout, 4, "Email liên hệ", _registerEmail);
            AddField(layout, 6, "Tên đăng nhập mong muốn", _registerUsername);
            AddField(layout, 8, "Mật khẩu", _registerPassword);
            // Xác nhận mật khẩu dùng chung hàng cuối bằng layout con.
            var confirmArea = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            confirmArea.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
            confirmArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            confirmArea.Controls.Add(MakeFieldLabel("Xác nhận mật khẩu"), 0, 0);
            confirmArea.Controls.Add(WrapInput(_registerConfirmPassword), 0, 1);
            layout.Controls.Add(confirmArea, 0, 10);

            var bottomPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White
            };
            _registerMessage.Location = new Point(0, 0);
            _registerMessage.Size = new Size(Math.Max(260, _accountCard.ClientSize.Width - 70), 22);
            submit.Location = new Point(0, 24);
            submit.Size = new Size(300, 42);
            back.Location = new Point(0, 72);
            bottomPanel.Controls.Add(_registerMessage);
            bottomPanel.Controls.Add(submit);
            bottomPanel.Controls.Add(back);
            layout.Controls.Add(bottomPanel, 0, 11);

            _accountCard.Controls.Add(layout);
            _accountCard.ResumeLayout(true);
            _registerName.Focus();
        }

        private TableLayoutPanel CreateCardLayout(int rowCount)
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = rowCount,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            return layout;
        }

        private void AddField(TableLayoutPanel layout, int startRow, string label, TextBox input)
        {
            layout.Controls.Add(MakeFieldLabel(label), 0, startRow);
            layout.Controls.Add(WrapInput(input), 0, startRow + 1);
        }

        private Label MakeFieldLabel(string text)
        {
            var label = MakeLabel(text, 9.8F, Navy, true);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.BottomLeft;
            label.Padding = new Padding(0, 0, 0, 2);
            return label;
        }

        private TextBox MakeTextBox(string placeholder)
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 10.8F, FontStyle.Regular),
                ForeColor = Navy,
                BackColor = Color.White,
                BorderStyle = BorderStyle.None,
                PlaceholderText = placeholder,
                Margin = Padding.Empty
            };
        }

        private Control WrapInput(TextBox textBox)
        {
            var borderPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 6),
                Margin = new Padding(0, 2, 0, 3)
            };
            borderPanel.Paint += (_, e) =>
            {
                using var pen = new Pen(Border, 1.1F);
                e.Graphics.DrawRectangle(pen, 0, 0, borderPanel.Width - 1, borderPanel.Height - 1);
            };
            borderPanel.Controls.Add(textBox);
            return borderPanel;
        }

        private Button MakePrimaryButton(string text)
        {
            var button = new Button
            {
                Text = text,
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 10.5F, FontStyle.Bold),
                BackColor = Navy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                Margin = new Padding(0, 3, 0, 3)
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = ColorTranslator.FromHtml("#244765");
            return button;
        }

        private LinkLabel MakeLink(string text)
        {
            return new LinkLabel
            {
                Text = text,
                Font = new Font(UiFont, 9.5F, FontStyle.Regular),
                LinkColor = Navy,
                ActiveLinkColor = ColorTranslator.FromHtml("#47698F"),
                VisitedLinkColor = Navy,
                LinkBehavior = LinkBehavior.HoverUnderline,
                BackColor = Color.White,
                UseMnemonic = false,
                Cursor = Cursors.Hand
            };
        }

        private Label MakeLabel(string text, float size, Color color, bool bold)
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

        private void SubmitLogin()
        {
            string username = _loginUsername.Text.Trim();
            string password = _loginPassword.Text;
            if (string.IsNullOrWhiteSpace(username))
            {
                _loginMessage.Text = "Vui lòng nhập tên đăng nhập.";
                _loginUsername.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(password))
            {
                _loginMessage.Text = "Vui lòng nhập mật khẩu.";
                _loginPassword.Focus();
                return;
            }

            _loginMessage.Text = " ";
            LoginRequested?.Invoke(this, new LoginRequestedEventArgs(username, password));
        }

        private void SubmitRegistration()
        {
            string name = _registerName.Text.Trim();
            string email = _registerEmail.Text.Trim();
            string username = _registerUsername.Text.Trim();
            string password = _registerPassword.Text;
            string confirmation = _registerConfirmPassword.Text;

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(confirmation))
            {
                _registerMessage.Text = "Vui lòng điền đầy đủ các trường.";
                return;
            }
            if (!Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$"))
            {
                _registerMessage.Text = "Địa chỉ email chưa đúng định dạng.";
                _registerEmail.Focus();
                return;
            }
            if (password != confirmation)
            {
                _registerMessage.Text = "Mật khẩu xác nhận không trùng khớp.";
                _registerConfirmPassword.Focus();
                return;
            }

            _registerMessage.Text = " ";
            RegistrationRequested?.Invoke(
                this,
                new RegistrationRequestedEventArgs(name, email, username, password));
        }
        public void ShowLoginError(string message) => _loginMessage.Text = message;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _logoImage?.Dispose();
                _bannerImage?.Dispose();
                _logoImage = null;
                _bannerImage = null;
            }
            base.Dispose(disposing);
        }
    }

    public sealed class LoginRequestedEventArgs : EventArgs
    {
        public string Username { get; }
        public string Password { get; }

        public LoginRequestedEventArgs(string username, string password)
        {
            Username = username;
            Password = password;
        }
    }

    public sealed class RegistrationRequestedEventArgs : EventArgs
    {
        public string FullName { get; }
        public string Email { get; }
        public string Username { get; }
        public string Password { get; }

        public RegistrationRequestedEventArgs(string fullName, string email, string username, string password)
        {
            FullName = fullName;
            Email = email;
            Username = username;
            Password = password;
        }
    }
    
}
