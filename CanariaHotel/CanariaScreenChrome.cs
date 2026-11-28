using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace CanariaHotel
{
    /// <summary>
    /// Các thành phần dùng chung cho mọi màn hình khách hàng Canaria.
    /// Mục tiêu: chỉ có một cách dựng header, tiến trình và chân trang,
    /// tránh mỗi UserControl tự định nghĩa kích thước/font khác nhau.
    /// </summary>
    internal static class CanariaScreenChrome
    {
        private static readonly Color Navy = ColorTranslator.FromHtml("#183653");
        private static readonly Color NavyMuted = ColorTranslator.FromHtml("#687A91");
        private static readonly Color Border = ColorTranslator.FromHtml("#D9E3EF");
        private static readonly Color PaleBlue = ColorTranslator.FromHtml("#E8EEF6");
        public const int HeaderHeight = 112;
        public const int ProgressHeight = 68;
        public const int FooterHeight = 58;
        private const string UiFont = "Segoe UI";
        private const string BrandFont = "Palatino Linotype";
        private const string FooterText = "Bạn cần giúp đỡ? Vui lòng liên hệ quầy lễ tân nhé.";

        public static Control BuildHeader(Image? logoImage, Image? bannerImage)
        {
            var header = new Panel
            {
                Name = "pnlCanariaSharedHeader",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            header.Paint += (_, e) =>
            {
                Graphics g = e.Graphics;
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                if (bannerImage != null && header.ClientSize.Width > 520)
                {
                    int imageLeft = 405;
                    int rightInset = 245;
                    int imageWidth = header.ClientSize.Width - imageLeft - rightInset;
                    if (imageWidth > 0)
                    {
                        var imageBounds = new Rectangle(imageLeft, 0, imageWidth + rightInset, header.ClientSize.Height);
                        DrawCover(g, bannerImage, imageBounds, 0.78F);

                        var leftFadeBounds = new Rectangle(imageLeft - 45, 0, 340, header.ClientSize.Height);
                        using (var leftFade = new LinearGradientBrush(
                                   leftFadeBounds,
                                   Color.White,
                                   Color.FromArgb(0, Color.White),
                                   LinearGradientMode.Horizontal))
                        {
                            g.FillRectangle(leftFade, leftFadeBounds);
                        }

                        var rightFadeBounds = new Rectangle(
                            Math.Max(imageLeft, header.ClientSize.Width - 500),
                            0,
                            Math.Min(500, header.ClientSize.Width - Math.Max(imageLeft, header.ClientSize.Width - 500)),
                            header.ClientSize.Height);
                        if (rightFadeBounds.Width > 0)
                        {
                            using var rightFade = new LinearGradientBrush(
                                rightFadeBounds,
                                Color.FromArgb(0, Color.White),
                                Color.FromArgb(225, Color.White),
                                LinearGradientMode.Horizontal);
                            g.FillRectangle(rightFade, rightFadeBounds);
                        }
                    }
                }

                using var bottomLine = new Pen(Border, 1F);
                g.DrawLine(bottomLine, 0, header.ClientSize.Height - 1, header.ClientSize.Width, header.ClientSize.Height - 1);
            };

            var logo = new PictureBox
            {
                Name = "picCanariaLogoShared",
                Size = new Size(90, 84),
                Location = new Point(22, 13),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Image = logoImage,
                TabStop = false
            };

            var brand = new Label
            {
                Name = "lblCanariaBrandShared",
                Text = "Canaria",
                Font = new Font(BrandFont, 30F, FontStyle.Regular),
                ForeColor = Navy,
                BackColor = Color.Transparent,
                AutoSize = false,
                UseMnemonic = false,
                UseCompatibleTextRendering = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(120, 13),
                Size = new Size(240, 46)
            };

            var subBrand = new Label
            {
                Name = "lblCanariaSubBrandShared",
                Text = "B O U T I Q U E   H O T E L",
                Font = new Font(UiFont, 8.5F, FontStyle.Regular),
                ForeColor = NavyMuted,
                BackColor = Color.Transparent,
                AutoSize = false,
                UseMnemonic = false,
                UseCompatibleTextRendering = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(127, 59),
                Size = new Size(230, 20)
            };

            var divider = new Panel
            {
                Name = "pnlCanariaBrandDividerShared",
                BackColor = ColorTranslator.FromHtml("#AEBED0"),
                Size = new Size(1, 70),
                Location = new Point(386, 20)
            };

            var slogan = new Label
            {
                Name = "lblCanariaSloganShared",
                Text = "Trải nghiệm lưu trú\ntrọn vẹn hơn",
                Font = new Font(BrandFont, 16F, FontStyle.Italic),
                ForeColor = Navy,
                BackColor = Color.Transparent,
                AutoSize = false,
                UseCompatibleTextRendering = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(270, 76),
                Location = new Point(Math.Max(430, header.ClientSize.Width - 300), 15)
            };

            header.Resize += (_, _) =>
            {
                slogan.Left = Math.Max(425, header.ClientSize.Width - slogan.Width - 28);
                slogan.Invalidate();
                header.Invalidate();
            };

            header.Controls.Add(logo);
            header.Controls.Add(brand);
            header.Controls.Add(subBrand);
            header.Controls.Add(divider);
            header.Controls.Add(slogan);
            return header;
        }

        public static Control BuildProgress(int currentStep)
        {
            if (currentStep < 1 || currentStep > 4)
                throw new ArgumentOutOfRangeException(nameof(currentStep));

            string[] titles =
            {
                "Hình thức thuê & nhu cầu phòng",
                "Chọn phòng",
                "Thông tin khách lưu trú",
                "Xác nhận & thanh toán"
            };

            var host = new Panel
            {
                Name = "pnlCanariaSharedProgress",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(40, 4, 40, 4),
                Margin = Padding.Empty
            };

            var grid = new TableLayoutPanel
            {
                Name = "tlpCanariaSharedProgress",
                Dock = DockStyle.Fill,
                ColumnCount = 7,
                RowCount = 1,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 4F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 4F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 4F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));

            for (int i = 0; i < 4; i++)
            {
                int state = i + 1 < currentStep ? 1 : i + 1 == currentStep ? 2 : 0;
                grid.Controls.Add(BuildProgressStep(i + 1, titles[i], state), i * 2, 0);
                if (i < 3)
                    grid.Controls.Add(BuildConnector(), i * 2 + 1, 0);
            }

            host.Controls.Add(grid);
            return host;
        }

        private static Control BuildProgressStep(int number, string title, int state)
        {
            var cell = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 3),
                Padding = Padding.Empty
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42F));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            var circleHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = Padding.Empty
            };

            var circle = new Panel
            {
                Size = new Size(36, 36),
                // Nền cùng màu ô tiến trình; tránh tạo hình vuông Navy
                // phía sau đường tròn đang được chọn.
                BackColor = Color.White,
                Location = new Point(2, 13)
            };
            circle.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var fill = new SolidBrush(state == 0 ? Color.White : Navy);
                using var outline = new Pen(state == 0 ? Border : Navy, 1.4F);
                e.Graphics.FillEllipse(fill, 1, 1, 34, 34);
                e.Graphics.DrawEllipse(outline, 1, 1, 34, 34);
                string marker = state == 1 ? "✓" : number.ToString();
                using var font = new Font(UiFont, state == 1 ? 12.5F : 11.5F, FontStyle.Bold);
                TextRenderer.DrawText(
                    e.Graphics,
                    marker,
                    font,
                    new Rectangle(0, 0, 36, 36),
                    state == 0 ? Navy : Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
            circleHost.Controls.Add(circle);
            circleHost.Resize += (_, _) => circle.Top = Math.Max(0, (circleHost.ClientSize.Height - circle.Height) / 2);

            var label = new SingleLineLabel
            {
                Name = "lblBuoc" + number + "Shared",
                Text = title,
                Dock = DockStyle.Fill,
                Font = new Font(UiFont, 9.0F, state == 2 ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = state == 0 ? NavyMuted : Navy,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                UseCompatibleTextRendering = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(4, 0, 2, 0)
            };

            content.Controls.Add(circleHost, 0, 0);
            content.Controls.Add(label, 1, 0);
            cell.Controls.Add(content);

            if (state == 2)
            {
                var underline = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 3,
                    BackColor = Navy
                };
                cell.Controls.Add(underline);
            }

            return cell;
        }

        private static Control BuildConnector()
        {
            var connector = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = Padding.Empty
            };
            connector.Paint += (_, e) =>
            {
                int y = connector.ClientSize.Height / 2;
                using var pen = new Pen(Border, 1.25F);
                e.Graphics.DrawLine(pen, 1, y, Math.Max(1, connector.ClientSize.Width - 1), y);
            };
            return connector;
        }

        public static Control BuildFooter(Color? pageColor = null)
        {
            Color page = pageColor ?? ColorTranslator.FromHtml("#F4F7FB");
            return new FooterPanel(FooterText, page, Navy);
        }

        /// <summary>
        /// Chân trang tự vẽ trong một control duy nhất.
        /// Không dùng TableLayoutPanel nhiều cột nên không bị hụt chiều cao
        /// hoặc mất dòng chữ khi Windows thay đổi DPI.
        /// </summary>
        private sealed class FooterPanel : Panel
        {
            private readonly string _text;
            private readonly Color _textColor;
            private readonly Font _footerFont;

            public FooterPanel(string text, Color backColor, Color textColor)
            {
                _text = text;
                _textColor = textColor;
                BackColor = backColor;
                Dock = DockStyle.Fill;
                Margin = Padding.Empty;
                Padding = Padding.Empty;
                DoubleBuffered = true;
                _footerFont = new Font(BrandFont, 11.1F, FontStyle.Italic);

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

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(BackColor);

                using var borderPen = new Pen(Border, 1F);
                g.DrawLine(borderPen, 0, 0, ClientSize.Width, 0);

                int textWidth = TextRenderer.MeasureText(
                    _text,
                    _footerFont,
                    new Size(Math.Max(100, ClientSize.Width - 40), ClientSize.Height),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;

                int textLeft = Math.Max(20, (ClientSize.Width - textWidth) / 2);
                int textRight = Math.Min(ClientSize.Width - 20, textLeft + textWidth);
                int lineY = Math.Max(1, ClientSize.Height / 2);

                using var accentPen = new Pen(ColorTranslator.FromHtml("#B8C6D7"), 1F);
                int lineInset = 24;
                if (textLeft - lineInset > 18)
                    g.DrawLine(accentPen, 24, lineY, textLeft - lineInset, lineY);

                if (textRight + lineInset < ClientSize.Width - 18)
                    g.DrawLine(accentPen, textRight + lineInset, lineY,
                        ClientSize.Width - 24, lineY);

                var textBounds = new Rectangle(
                    Math.Max(12, textLeft - 8),
                    2,
                    Math.Max(1, Math.Min(ClientSize.Width - 24, textWidth + 16)),
                    Math.Max(1, ClientSize.Height - 4));

                TextRenderer.DrawText(
                    g,
                    _text,
                    _footerFont,
                    textBounds,
                    _textColor,
                    TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPadding);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    _footerFont.Dispose();

                base.Dispose(disposing);
            }
        }

        /// <summary>
        /// Nhãn một dòng dành cho thanh tiến trình, tránh tự xuống dòng
        /// trong các độ phân giải/DPI khác nhau.
        /// </summary>
        private sealed class SingleLineLabel : Label
        {
            public SingleLineLabel()
            {
                AutoSize = false;
                UseMnemonic = false;
                UseCompatibleTextRendering = false;
                AutoEllipsis = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Color background = BackColor;
                using (var brush = new SolidBrush(background))
                    e.Graphics.FillRectangle(brush, ClientRectangle);

                TextRenderer.DrawText(
                    e.Graphics,
                    Text,
                    Font,
                    new Rectangle(
                        Padding.Left,
                        0,
                        Math.Max(1, ClientSize.Width - Padding.Horizontal),
                        ClientSize.Height),
                    ForeColor,
                    TextFormatFlags.Left |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPrefix |
                    TextFormatFlags.NoPadding);
            }
        }

        private static void DrawCover(Graphics graphics, Image image, Rectangle destination, float opacity)
        {
            if (destination.Width <= 0 || destination.Height <= 0)
                return;

            float targetRatio = destination.Width / (float)destination.Height;
            float sourceRatio = image.Width / (float)image.Height;
            Rectangle source;
            if (sourceRatio > targetRatio)
            {
                int width = Math.Max(1, (int)Math.Round(image.Height * targetRatio));
                source = new Rectangle((image.Width - width) / 2, 0, width, image.Height);
            }
            else
            {
                int height = Math.Max(1, (int)Math.Round(image.Width / targetRatio));
                source = new Rectangle(0, (image.Height - height) / 2, image.Width, height);
            }

            using var attributes = new ImageAttributes();
            var matrix = new ColorMatrix { Matrix33 = Math.Clamp(opacity, 0F, 1F) };
            attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            graphics.DrawImage(
                image,
                destination,
                source.X,
                source.Y,
                source.Width,
                source.Height,
                GraphicsUnit.Pixel,
                attributes);
        }
    }
}
