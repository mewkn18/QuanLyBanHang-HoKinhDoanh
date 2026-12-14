using System.Drawing.Printing;
using System.Globalization;
using Common;
using Common.Networking;
using QLBH.Ui;
using ProtocolMessage = Common.Message;

namespace ClientPOS;

/// <summary>
/// Kết ca giữa ngày / cuối ngày trên máy POS.
///  1. GET_SHIFT_SUMMARY: server tính số liệu từ đầu ca tới giờ (số đơn, doanh thu, tiền mặt, chuyển khoản, ghi nợ).
///  2. Thu ngân nhập tiền đầu ca + tiền đếm thực tế trong két -> máy tính chênh lệch.
///  3. CLOSE_SHIFT: server tính lại, lưu bảng KetCa, trả SHIFT_CLOSED -> in phiếu kết ca khổ 80mm.
/// </summary>
public sealed class ShiftDialog : Form
{
    private sealed record SummaryDto(DateTime From, DateTime To, string Cashier, int OrderCount, decimal Revenue,
        decimal Cash, decimal Transfer, decimal Debt, decimal OpeningCash, decimal ExpectedCash);
    public sealed record ClosedDto(int ShiftId, string Type, DateTime From, DateTime To, string Cashier, int OrderCount,
        decimal Revenue, decimal Cash, decimal Transfer, decimal Debt, decimal OpeningCash, decimal ExpectedCash,
        decimal CountedCash, decimal Difference, string? Note);
    private sealed record ErrorDto(string? Message);

    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private readonly NetworkClient _client;
    private SummaryDto? _sum;
    private string _type = "MID";

    private readonly Button _btnMid, _btnEnd, _btnConfirm;
    private readonly Label _period = new() { Tag = "no-theme", AutoSize = true };
    private readonly Label _vOrders = new(), _vRevenue = new(), _vCash = new(), _vTransfer = new(), _vDebt = new(), _vExpected = new();
    private readonly TextBox _txtOpening = new(), _txtCounted = new(), _txtNote = new();
    private readonly Label _diff = new() { Tag = "no-theme", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };

    public ClosedDto? Result { get; private set; }

    public ShiftDialog(NetworkClient client)
    {
        _client = client;
        Text = "Kết ca";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(860, 600);
        BackColor = UiTheme.Surface;
        Font = new Font(UiTheme.FontFamily, 11F);

        Controls.Add(Cap("LOẠI KẾT CA", 24, 18));
        _btnMid = Toggle("Kết ca giữa ngày", 24, 44);
        _btnEnd = Toggle("Kết ca cuối ngày", 252, 44);
        _btnMid.Click += (_, _) => SetType("MID");
        _btnEnd.Click += (_, _) => SetType("END");
        _period.Location = new Point(482, 62);
        _period.ForeColor = UiTheme.MutedText;
        _period.Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold);

        // Số liệu trong ca (6 ô)
        var grid = new TableLayoutPanel { Location = new Point(24, 120), Size = new Size(812, 220), ColumnCount = 3, RowCount = 2, Tag = "no-theme" };
        for (int i = 0; i < 3; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        for (int i = 0; i < 2; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        grid.Controls.Add(Stat("Số đơn", _vOrders, UiTheme.Text), 0, 0);
        grid.Controls.Add(Stat("Doanh thu", _vRevenue, UiTheme.Success), 1, 0);
        grid.Controls.Add(Stat("Ghi nợ (chưa thu)", _vDebt, UiTheme.Warning), 2, 0);
        grid.Controls.Add(Stat("Tiền mặt thu", _vCash, UiTheme.Text), 0, 1);
        grid.Controls.Add(Stat("Chuyển khoản", _vTransfer, Color.FromArgb(37, 99, 235)), 1, 1);
        grid.Controls.Add(Stat("Tiền két dự kiến", _vExpected, UiTheme.PrimaryDark), 2, 1);

        // Nhập tiền
        Controls.Add(Cap("TIỀN ĐẦU CA (trong két lúc nhận ca)", 24, 356));
        StyleMoneyBox(_txtOpening, 24, 380);
        Controls.Add(Cap("TIỀN ĐẾM THỰC TẾ TRONG KÉT", 300, 356));
        StyleMoneyBox(_txtCounted, 300, 380);
        _diff.SetBounds(576, 380, 260, 50);
        _diff.Font = new Font(UiTheme.FontFamily, 13F, FontStyle.Bold);
        Controls.Add(Cap("GHI CHÚ (không bắt buộc)", 24, 446));
        _txtNote.SetBounds(24, 470, 812, 34);
        _txtNote.Font = new Font(UiTheme.FontFamily, 11F);
        _txtNote.BorderStyle = BorderStyle.FixedSingle;
        _txtOpening.TextChanged += (_, _) => Recalc();
        _txtCounted.TextChanged += (_, _) => Recalc();

        var btnCancel = Big("Hủy", 24, 524, 200, 56, UiTheme.Card, UiTheme.Danger, 12F, true);
        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _btnConfirm = Big("XÁC NHẬN KẾT CA & IN PHIẾU", 476, 524, 360, 56, UiTheme.Primary, Color.White, 13F, false);
        _btnConfirm.Click += async (_, _) => await ConfirmAsync();

        Controls.AddRange(new Control[] { _btnMid, _btnEnd, _period, grid, _txtOpening, _txtCounted, _diff, _txtNote, btnCancel, _btnConfirm });
        CancelButton = btnCancel;
        SetType(DateTime.Now.Hour >= 17 ? "END" : "MID");
        Shown += async (_, _) => await LoadAsync();
    }

    private static Label Cap(string text, int x, int y) => new()
    {
        Text = text, AutoSize = true, Location = new Point(x, y), Tag = "no-theme", UseMnemonic = false,
        ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 9.5F, FontStyle.Bold),
    };

    private static Panel Stat(string caption, Label value, Color color)
    {
        var p = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 12), BackColor = UiTheme.Card, Tag = "no-theme" };
        p.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, p.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        p.Controls.Add(new Label
        {
            Text = caption, AutoSize = true, Location = new Point(16, 12), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 10F),
        });
        value.AutoSize = true;
        value.Location = new Point(14, 40);
        value.Text = "…";
        value.ForeColor = color;
        value.Font = new Font(UiTheme.FontFamily, 18F, FontStyle.Bold);
        value.Tag = "no-theme";
        p.Controls.Add(value);
        return p;
    }

    private static void StyleMoneyBox(TextBox t, int x, int y)
    {
        t.SetBounds(x, y, 260, 50);
        t.Font = new Font(UiTheme.FontFamily, 18F, FontStyle.Bold);
        t.BorderStyle = BorderStyle.FixedSingle;
        t.TextAlign = HorizontalAlignment.Right;
        t.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
    }

    private Button Toggle(string text, int x, int y) => Big(text, x, y, 216, 58, UiTheme.Card, UiTheme.Text, 12F, true);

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

    private void SetType(string type)
    {
        _type = type;
        foreach ((Button b, string t) in new[] { (_btnMid, "MID"), (_btnEnd, "END") })
        {
            bool on = t == type;
            b.BackColor = on ? UiTheme.Primary : UiTheme.Card;
            b.ForeColor = on ? Color.White : UiTheme.Text;
            b.FlatAppearance.BorderSize = on ? 0 : 1;
        }
    }

    private static decimal Parse(TextBox t) =>
        decimal.TryParse(t.Text.Replace(".", "").Replace(",", ""), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0;

    private static string Money(decimal v) => v.ToString("N0", Vi) + " đ";

    private async Task LoadAsync()
    {
        try
        {
            ProtocolMessage resp = await _client.SendRequestAsync(MessageTypes.GetShiftSummary, new { });
            if (resp.Type == MessageTypes.Error)
            {
                MessageBox.Show(this, resp.GetData<ErrorDto>()?.Message ?? "Server từ chối.", "Kết ca", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _sum = resp.GetData<SummaryDto>();
            if (_sum == null) return;
            _period.Text = $"Ca: {_sum.From:HH:mm dd/MM} → {_sum.To:HH:mm dd/MM}";
            _vOrders.Text = _sum.OrderCount.ToString("N0", Vi);
            _vRevenue.Text = Money(_sum.Revenue);
            _vCash.Text = Money(_sum.Cash);
            _vTransfer.Text = Money(_sum.Transfer);
            _vDebt.Text = Money(_sum.Debt);
            _txtOpening.Text = _sum.OpeningCash.ToString("0", CultureInfo.InvariantCulture);
            Recalc();
            _txtCounted.Focus();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Không tải được số liệu ca: " + ex.Message, "Kết ca", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void Recalc()
    {
        if (_sum == null) return;
        decimal expected = Parse(_txtOpening) + _sum.Cash;
        _vExpected.Text = Money(expected);
        if (_txtCounted.Text.Length == 0)
        {
            _diff.Text = "Nhập số tiền đếm được";
            _diff.ForeColor = UiTheme.MutedText;
            return;
        }
        decimal diff = Parse(_txtCounted) - expected;
        _diff.Text = diff == 0 ? "Khớp két ✓" : diff > 0 ? $"Dư {Money(diff)}" : $"Thiếu {Money(-diff)}";
        _diff.ForeColor = diff == 0 ? UiTheme.Success : diff > 0 ? UiTheme.Warning : UiTheme.Danger;
    }

    private async Task ConfirmAsync()
    {
        if (_sum == null) return;
        if (_txtCounted.Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "Nhập số tiền đếm thực tế trong két.", "Kết ca", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtCounted.Focus();
            return;
        }
        string label = _type == "END" ? "KẾT CA CUỐI NGÀY" : "KẾT CA GIỮA NGÀY";
        if (MessageBox.Show(this, $"Xác nhận {label}?", "Kết ca", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _btnConfirm.Enabled = false;
        try
        {
            ProtocolMessage resp = await _client.SendRequestAsync(MessageTypes.CloseShift, new
            {
                type = _type, openingCash = Parse(_txtOpening), countedCash = Parse(_txtCounted), note = _txtNote.Text.Trim(),
            });
            if (resp.Type == MessageTypes.Error)
            {
                MessageBox.Show(this, resp.GetData<ErrorDto>()?.Message ?? "Server từ chối.", "Kết ca", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Result = resp.GetData<ClosedDto>();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Không kết ca được: " + ex.Message, "Kết ca", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed) _btnConfirm.Enabled = true;
        }
    }
}

/// <summary>Thông tin cửa hàng in trên phiếu, đọc từ thanhtoan.txt (ten_cua_hang, dia_chi, dien_thoai).</summary>
public sealed record StoreInfo(string Name, string Address, string Phone)
{
    public static StoreInfo Load()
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
        return new StoreInfo(Get("ten_cua_hang", "TẠP HÓA HỘ KINH DOANH"), Get("dia_chi", "Khu phố 6, P. Linh Trung, TP. Thủ Đức"),
            Get("dien_thoai", "0901 000 000"));
    }
}

/// <summary>
/// Vẽ phiếu kiểu máy in nhiệt khổ 80mm (dùng cho hóa đơn và phiếu kết ca).
/// Gọi các hàm Title / Line / Row / Divider theo thứ tự, mỗi hàm tự xuống dòng.
/// </summary>
public sealed class ReceiptWriter
{
    public const int PaperWidth = 315;   // 80mm = 3.15 inch (đơn vị 1/100 inch)
    private readonly Graphics _g;
    private readonly float _left, _width;
    public float Y { get; private set; }

    private static readonly Font FTitle = new("Arial", 13F, FontStyle.Bold);
    private static readonly Font FBig = new("Arial", 12F, FontStyle.Bold);
    private static readonly Font FBold = new("Arial", 8.5F, FontStyle.Bold);
    private static readonly Font FText = new("Arial", 8.5F);
    private static readonly Font FSmall = new("Arial", 7.5F);

    public ReceiptWriter(Graphics g, float left, float top, float width)
    {
        _g = g;
        _left = left;
        _width = width;
        Y = top;
    }

    public void Center(string text, bool title = false, bool small = false, bool bold = false)
    {
        Font f = title ? FTitle : small ? FSmall : bold ? FBold : FText;
        using var fmt = new StringFormat { Alignment = StringAlignment.Center };
        SizeF sz = _g.MeasureString(text, f, (int)_width, fmt);
        _g.DrawString(text, f, Brushes.Black, new RectangleF(_left, Y, _width, sz.Height), fmt);
        Y += sz.Height + 1;
    }

    public void Text(string text, bool bold = false)
    {
        Font f = bold ? FBold : FText;
        SizeF sz = _g.MeasureString(text, f, (int)_width);
        _g.DrawString(text, f, Brushes.Black, new RectangleF(_left, Y, _width, sz.Height));
        Y += sz.Height + 1;
    }

    /// <summary>Một dòng: chữ bên trái, số bên phải.</summary>
    public void Row(string left, string right, bool bold = false, bool big = false)
    {
        Font f = big ? FBig : bold ? FBold : FText;
        using var rightFmt = new StringFormat { Alignment = StringAlignment.Far };
        float h = _g.MeasureString("Ag", f).Height;
        _g.DrawString(left, f, Brushes.Black, new RectangleF(_left, Y, _width * 0.62f, h));
        _g.DrawString(right, f, Brushes.Black, new RectangleF(_left, Y, _width, h), rightFmt);
        Y += h + 1;
    }

    public void Divider(bool dashed = true)
    {
        Y += 3;
        using var pen = new Pen(Color.Black, 1) { DashStyle = dashed ? System.Drawing.Drawing2D.DashStyle.Dash : System.Drawing.Drawing2D.DashStyle.Solid };
        _g.DrawLine(pen, _left, Y, _left + _width, Y);
        Y += 5;
    }

    public void Space(float h = 6) => Y += h;

    /// <summary>Cấu hình PrintDocument thành cuộn giấy 80mm, chiều dài theo nội dung.</summary>
    public static void SetupRoll(PrintDocument doc, int heightHundredthsInch)
    {
        doc.DefaultPageSettings.PaperSize = new PaperSize("Cuộn 80mm", PaperWidth, Math.Max(400, heightHundredthsInch));
        doc.DefaultPageSettings.Margins = new Margins(12, 12, 10, 10);
    }

    public static string Money(decimal v) => v.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
}
