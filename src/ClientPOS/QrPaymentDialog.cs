using System.Globalization;
using System.Text;
using QLBH.Ui;
using QRCoder;

namespace ClientPOS;

/// <summary>
/// Màn hình thanh toán chuyển khoản: hiện mã VietQR (chuẩn EMVCo / NAPAS, app ngân hàng nào cũng quét được)
/// có sẵn số tiền + nội dung, kèm đồng hồ đếm ngược. Thu ngân thấy tiền về thì bấm "Đã nhận tiền".
/// Tài khoản nhận lấy từ file thanhtoan.txt cạnh file .exe (xem BankConfig).
/// Không gọi tới ngân hàng: xác nhận là do thu ngân kiểm tra thông báo biến động số dư.
/// </summary>
public sealed class QrPaymentDialog : Form
{
    private const int TimeoutSeconds = 5 * 60;

    private readonly decimal _amount;
    private readonly BankConfig _bank;
    private readonly string _content;
    private readonly PictureBox _qr = new() { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White, Tag = "no-theme" };
    private readonly Label _countdown = new() { Tag = "no-theme", TextAlign = ContentAlignment.MiddleCenter };
    private readonly Label _expired = new() { Tag = "no-theme", TextAlign = ContentAlignment.MiddleCenter, Visible = false };
    private readonly Button _btnPaid;
    private readonly Button _btnRenew;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private DateTime _deadline;

    public QrPaymentDialog(decimal amount)
    {
        _amount = amount;
        _bank = BankConfig.Load();
        _content = "QLBH " + DateTime.Now.ToString("ddMMHHmmss", CultureInfo.InvariantCulture);

        Text = "Thanh toán chuyển khoản";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(820, 560);
        BackColor = UiTheme.Surface;
        Font = new Font(UiTheme.FontFamily, 11F);

        // Cột trái: mã QR + đếm ngược
        var qrCard = new Panel { BackColor = UiTheme.Card, Tag = "no-theme" };
        qrCard.SetBounds(24, 24, 360, 430);
        qrCard.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, qrCard.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        _qr.SetBounds(20, 20, 320, 320);
        _expired.SetBounds(20, 20, 320, 320);
        _expired.BackColor = Color.FromArgb(235, 255, 255, 255);
        _expired.ForeColor = UiTheme.Danger;
        _expired.Font = new Font(UiTheme.FontFamily, 16F, FontStyle.Bold);
        _expired.Text = "Mã QR đã hết hạn\nBấm \"Tạo lại mã\"";
        _countdown.SetBounds(20, 352, 320, 60);
        _countdown.Font = new Font(UiTheme.FontFamily, 22F, FontStyle.Bold);
        qrCard.Controls.Add(_expired);
        qrCard.Controls.Add(_qr);
        qrCard.Controls.Add(_countdown);
        _expired.BringToFront();

        // Cột phải: thông tin chuyển khoản
        int x = 408;
        Controls.Add(Caption("SỐ TIỀN CẦN CHUYỂN", x, 28));
        Controls.Add(new Label
        {
            Text = Money(amount), AutoSize = false, Location = new Point(x - 2, 52), Size = new Size(390, 60), Tag = "no-theme",
            ForeColor = UiTheme.Success, Font = new Font(UiTheme.FontFamily, 30F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft,
        });
        int y = 128;
        foreach ((string cap, string val) in new[]
                 {
                     ("NGÂN HÀNG", _bank.BankName), ("SỐ TÀI KHOẢN", _bank.AccountNo),
                     ("CHỦ TÀI KHOẢN", _bank.AccountName), ("NỘI DUNG CHUYỂN KHOẢN", _content),
                 })
        {
            Controls.Add(Caption(cap, x, y));
            Controls.Add(new Label
            {
                Text = val, AutoSize = false, AutoEllipsis = true, Location = new Point(x, y + 22), Size = new Size(390, 30),
                ForeColor = UiTheme.Text, Font = new Font(UiTheme.FontFamily, 14F, FontStyle.Bold), Tag = "no-theme", UseMnemonic = false,
            });
            y += 66;
        }
        Controls.Add(new Label
        {
            Text = "Mở app ngân hàng → Quét mã QR. Kiểm tra thông báo tiền về rồi bấm \"Đã nhận tiền\".",
            AutoSize = false, Location = new Point(x, y + 4), Size = new Size(390, 48), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 9.5F),
        });

        // Nút
        var btnCancel = Big("Hủy", 24, 476, 170, 64, UiTheme.Card, UiTheme.Danger, 13F, border: true);
        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _btnRenew = Big("Tạo lại mã", 204, 476, 180, 64, UiTheme.Card, UiTheme.PrimaryDark, 13F, border: true);
        _btnRenew.Click += (_, _) => StartCountdown();
        _btnPaid = Big("ĐÃ NHẬN TIỀN", 408, 476, 388, 64, UiTheme.Success, Color.White, 16F, border: false);
        _btnPaid.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        Controls.AddRange(new Control[] { qrCard, btnCancel, _btnRenew, _btnPaid });
        CancelButton = btnCancel;

        _timer.Tick += (_, _) => Tick();
        FormClosed += (_, _) => { _timer.Stop(); _timer.Dispose(); _qr.Image?.Dispose(); };
        Shown += (_, _) => StartCountdown();
    }

    private void StartCountdown()
    {
        try
        {
            string payload = VietQr.Build(_bank.Bin, _bank.AccountNo, _amount, _content);
            using var gen = new QRCodeGenerator();
            using QRCodeData data = gen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
            byte[] png = new PngByteQRCode(data).GetGraphic(12);
            using var ms = new MemoryStream(png);
            _qr.Image?.Dispose();
            _qr.Image = new Bitmap(Image.FromStream(ms));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Không tạo được mã QR: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        _deadline = DateTime.Now.AddSeconds(TimeoutSeconds);
        _expired.Visible = false;
        _btnPaid.Enabled = true;
        _btnRenew.Visible = false;
        _timer.Start();
        Tick();
    }

    private void Tick()
    {
        TimeSpan left = _deadline - DateTime.Now;
        if (left <= TimeSpan.Zero)
        {
            _timer.Stop();
            _countdown.Text = "00:00";
            _countdown.ForeColor = UiTheme.Danger;
            _expired.Visible = true;
            _btnRenew.Visible = true;
            return;
        }
        _countdown.Text = $"{(int)left.TotalMinutes:00}:{left.Seconds:00}";
        _countdown.ForeColor = left.TotalSeconds <= 60 ? UiTheme.Danger : UiTheme.PrimaryDark;
    }

    private static Label Caption(string text, int x, int y) => new()
    {
        Text = text, AutoSize = true, Location = new Point(x, y), Tag = "no-theme",
        ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 9.5F, FontStyle.Bold),
    };

    private static Button Big(string text, int x, int y, int w, int h, Color back, Color fore, float size, bool border)
    {
        var b = new Button
        {
            Text = text, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, BackColor = back, ForeColor = fore,
            Font = new Font(UiTheme.FontFamily, size, FontStyle.Bold), Cursor = Cursors.Hand, TabStop = false, Tag = "no-theme",
        };
        b.SetBounds(x, y, w, h);
        b.FlatAppearance.BorderSize = border ? 1 : 0;
        b.FlatAppearance.BorderColor = UiTheme.Border;
        return b;
    }

    private static string Money(decimal v) => v.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " đ";
}

/// <summary>
/// Tài khoản nhận tiền, đọc từ thanhtoan.txt cạnh file .exe. Mỗi dòng "khóa = giá trị":
///   bin = 970436              (mã BIN ngân hàng theo NAPAS, ví dụ Vietcombank 970436, MB 970422, Techcombank 970407)
///   ten_ngan_hang = Vietcombank
///   so_tai_khoan = 0123456789
///   chu_tai_khoan = NGUYEN VAN QUAN
/// </summary>
public sealed record BankConfig(string Bin, string BankName, string AccountNo, string AccountName)
{
    public static BankConfig Load()
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "thanhtoan.txt");
            if (File.Exists(path))
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    int eq = line.IndexOf('=');
                    if (line.StartsWith('#') || eq <= 0) continue;
                    d[line[..eq].Trim()] = line[(eq + 1)..].Trim();
                }
        }
        catch { /* dùng mặc định */ }

        string Get(string k, string def) => d.TryGetValue(k, out var v) && v.Length > 0 ? v : def;
        return new BankConfig(Get("bin", "970436"), Get("ten_ngan_hang", "Vietcombank"),
            Get("so_tai_khoan", "0123456789"), Get("chu_tai_khoan", "HO KINH DOANH DEMO"));
    }
}

/// <summary>Tạo chuỗi VietQR (chuẩn EMVCo Merchant-Presented QR của NAPAS, dịch vụ chuyển nhanh 24/7 tới tài khoản).</summary>
public static class VietQr
{
    public static string Build(string bin, string accountNo, decimal amount, string content)
    {
        string beneficiary = Tlv("00", bin) + Tlv("01", accountNo);
        string merchant = Tlv("00", "A000000727") + Tlv("01", beneficiary) + Tlv("02", "QRIBFTTA");
        var sb = new StringBuilder()
            .Append(Tlv("00", "01"))                // phiên bản
            .Append(Tlv("01", "12"))                // mã động (có số tiền)
            .Append(Tlv("38", merchant))            // thông tin người nhận (NAPAS)
            .Append(Tlv("53", "704"))               // tiền tệ VND
            .Append(Tlv("54", decimal.Truncate(amount).ToString(CultureInfo.InvariantCulture)))
            .Append(Tlv("58", "VN"))
            .Append(Tlv("62", Tlv("08", Ascii(content))))  // nội dung chuyển khoản
            .Append("6304");
        return sb + Crc16(sb.ToString()).ToString("X4");
    }

    private static string Tlv(string id, string value) => id + value.Length.ToString("00") + value;

    /// <summary>Nội dung chỉ nên dùng chữ không dấu, số, khoảng trắng.</summary>
    private static string Ascii(string s)
    {
        string n = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (char c in n)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            char ch = c == 'đ' ? 'd' : c == 'Đ' ? 'D' : c;
            if (ch < 128 && (char.IsLetterOrDigit(ch) || ch == ' ')) sb.Append(ch);
        }
        return sb.Length > 25 ? sb.ToString()[..25] : sb.ToString();
    }

    /// <summary>CRC-16/CCITT-FALSE (đa thức 0x1021, khởi tạo 0xFFFF) theo chuẩn EMVCo.</summary>
    private static ushort Crc16(string data)
    {
        ushort crc = 0xFFFF;
        foreach (byte b in Encoding.ASCII.GetBytes(data))
        {
            crc ^= (ushort)(b << 8);
            for (int i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc;
    }
}
