using System.Globalization;
using QLBH.Ui;

namespace ClientPOS;

/// <summary>
/// Màn hình thanh toán cho máy POS cảm ứng (không cần chuột, không cần bàn phím):
///  - 3 nút lớn chọn hình thức: Tiền mặt / Chuyển khoản / Ghi nợ
///  - Số điện thoại khách (không bắt buộc): nhập bằng bàn phím số trên màn hình, tự tra tên khách
///  - Tiền khách đưa: bàn phím số + nút mệnh giá nhanh, tự tính tiền thừa / còn thiếu / còn nợ
/// Kết quả trả về qua Method, Paid, CustomerId; POSForm dùng lại hàm thanh toán có sẵn để gửi CREATE_ORDER.
/// </summary>
public sealed class CheckoutDialog : Form
{
    public sealed record CustomerInfo(int Id, string Name, string? Phone, decimal Debt);

    public string Method { get; private set; } = "CASH";
    public decimal Paid { get; private set; }
    public int? CustomerId => _customer?.Id;
    public string? CustomerName => _customer?.Name;

    private readonly decimal _total;
    private readonly Func<string, Task<CustomerInfo?>> _findByPhone;
    private readonly Func<string, string, Task<CustomerInfo?>> _addCustomer;
    private readonly CultureInfo _vi = CultureInfo.GetCultureInfo("vi-VN");

    private CustomerInfo? _customer;
    private string _phone = "";
    private string _amount = "";
    private bool _phoneActive;          // true: bàn phím số đang nhập SĐT; false: đang nhập tiền
    private string _lookedUpPhone = "";

    private readonly Button _btnCash, _btnTransfer, _btnDebt;
    private readonly Label _phoneBox = new();
    private readonly Label _amountBox = new();
    private readonly Label _lblAmountCaption = new();
    private readonly Label _lblCustomer = new();
    private readonly Label _lblChange = new();
    private readonly TextBox _txtNewName = new() { PlaceholderText = "Tên khách mới" };
    private readonly Button _btnAddCustomer;
    private readonly Panel _quickRow = new();
    private readonly Button _btnConfirm;
    private readonly Label _phoneCaption = new();
    private readonly Button _btnClearPhone;

    private static readonly Color Ink = UiTheme.Text;

    public CheckoutDialog(decimal total,
        Func<string, Task<CustomerInfo?>> findByPhone,
        Func<string, string, Task<CustomerInfo?>> addCustomer)
    {
        _total = total;
        _findByPhone = findByPhone;
        _addCustomer = addCustomer;

        Text = "Thanh toán";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(1040, 700);
        BackColor = UiTheme.Surface;
        Font = new Font(UiTheme.FontFamily, 12F);
        KeyPreview = true;

        // ----- Tổng tiền -----
        var totalCard = Card(24, 20, 600, 124);
        totalCard.Controls.Add(Caption("TỔNG CẦN THANH TOÁN", 20, 14));
        totalCard.Controls.Add(new Label
        {
            Text = Money(total), AutoSize = false, Location = new Point(14, 40), Size = new Size(570, 76), Tag = "no-theme",
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = UiTheme.Success, Font = new Font(UiTheme.FontFamily, 32F, FontStyle.Bold),
        });

        // ----- Hình thức thanh toán -----
        Controls.Add(Caption("HÌNH THỨC THANH TOÁN", 26, 160));
        _btnCash = Toggle("Tiền mặt", 24, 186);
        _btnTransfer = Toggle("Chuyển khoản", 228, 186);
        _btnDebt = Toggle("Ghi nợ", 432, 186);
        _btnCash.Click += (_, _) => SetMethod("CASH");
        _btnTransfer.Click += (_, _) => SetMethod("TRANSFER");
        _btnDebt.Click += (_, _) => SetMethod("DEBT");

        // ----- Khách hàng -----
        _phoneCaption.AutoSize = true;
        _phoneCaption.Location = new Point(26, 282);
        _phoneCaption.Tag = "no-theme";
        _phoneCaption.Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold);
        Controls.Add(_phoneCaption);
        StyleField(_phoneBox, 24, 308, 330);
        _phoneBox.Click += (_, _) => SetActive(phone: true);
        var btnFind = Big("Tìm", 364, 308, 110, 56, UiTheme.Primary, Color.White, 12F);
        btnFind.Click += async (_, _) => await LookupAsync(force: true);
        var btnClearPhone = Big("Khách lẻ", 484, 308, 140, 56, UiTheme.Card, UiTheme.PrimaryDark, 12F);
        _btnClearPhone = btnClearPhone;
        btnClearPhone.Click += (_, _) => { _phone = ""; _customer = null; _lookedUpPhone = ""; ShowCustomer(""); Refresh2(); };

        _lblCustomer.SetBounds(26, 370, 600, 28);
        _lblCustomer.AutoEllipsis = true;
        _lblCustomer.Font = new Font(UiTheme.FontFamily, 12F, FontStyle.Bold);
        _lblCustomer.Tag = "no-theme";
        _txtNewName.SetBounds(24, 402, 380, 40);
        _txtNewName.Font = new Font(UiTheme.FontFamily, 13F);
        _btnAddCustomer = Big("Lưu khách mới", 414, 400, 210, 44, UiTheme.Primary, Color.White, 11F);
        _btnAddCustomer.Click += async (_, _) => await AddCustomerAsync();

        // ----- Tiền khách đưa -----
        _lblAmountCaption.SetBounds(26, 458, 600, 24);
        _lblAmountCaption.Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold);
        _lblAmountCaption.ForeColor = UiTheme.MutedText;
        _lblAmountCaption.Tag = "no-theme";
        StyleField(_amountBox, 24, 484, 300);
        _amountBox.Click += (_, _) => SetActive(phone: false);
        _lblChange.SetBounds(336, 484, 290, 56);
        _lblChange.AutoEllipsis = true;
        _lblChange.Font = new Font(UiTheme.FontFamily, 15F, FontStyle.Bold);
        _lblChange.TextAlign = ContentAlignment.MiddleLeft;
        _lblChange.Tag = "no-theme";

        _quickRow.SetBounds(24, 552, 600, 56);
        int qx = 0;
        foreach ((string text, decimal value) in new[] { ("Đủ tiền", total), ("50.000", 50_000m), ("100.000", 100_000m), ("200.000", 200_000m), ("500.000", 500_000m) })
        {
            var q = Big(text, qx, 0, 112, 56, UiTheme.Card, UiTheme.PrimaryDark, 12F);
            decimal v = value;
            q.Click += (_, _) => { _amount = v.ToString("0", CultureInfo.InvariantCulture); SetActive(phone: false); };
            _quickRow.Controls.Add(q);
            qx += 122;
        }

        // ----- Bàn phím số -----
        Controls.Add(Caption("BÀN PHÍM SỐ", 662, 20));
        string[] keys = { "7", "8", "9", "4", "5", "6", "1", "2", "3", "000", "0", "⌫" };
        for (int i = 0; i < keys.Length; i++)
        {
            string k = keys[i];
            var b = Big(k, 660 + (i % 3) * 122, 50 + (i / 3) * 98, 112, 88, UiTheme.Card, Ink, 22F);
            b.Click += (_, _) => Press(k);
            Controls.Add(b);
        }
        var btnClearAll = Big("Xóa hết", 660, 446, 356, 64, UiTheme.Card, UiTheme.Danger, 13F);
        btnClearAll.Click += (_, _) => Press("C");

        // ----- Nút cuối -----
        var btnCancel = Big("Hủy", 24, 624, 600, 60, UiTheme.Card, UiTheme.Danger, 13F);
        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _btnConfirm = Big("XÁC NHẬN\nTHANH TOÁN", 660, 530, 356, 154, UiTheme.Success, Color.White, 18F);
        _btnConfirm.Click += async (_, _) => await ConfirmAsync();

        Controls.AddRange(new Control[]
        {
            totalCard, _btnCash, _btnTransfer, _btnDebt, _phoneBox, btnFind, btnClearPhone,
            _lblCustomer, _txtNewName, _btnAddCustomer, _lblAmountCaption, _amountBox, _lblChange, _quickRow,
            btnClearAll, btnCancel, _btnConfirm,
        });
        CancelButton = btnCancel;

        // Bàn phím vật lý vẫn dùng được (nếu máy có).
        KeyPress += (_, e) =>
        {
            if (_txtNewName.Focused) return;
            if (char.IsDigit(e.KeyChar)) { Press(e.KeyChar.ToString()); e.Handled = true; }
            else if (e.KeyChar == '\b') { Press("⌫"); e.Handled = true; }
        };

        SetMethod("CASH");
        ShowCustomer("");
        SetActive(phone: false);
    }

    // ---------- Tạo control ----------

    private static Label Caption(string text, int x, int y) => new()
    {
        Text = text, AutoSize = true, Location = new Point(x, y), Tag = "no-theme",
        ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold),
    };

    private static Panel Card(int x, int y, int w, int h)
    {
        var p = new Panel { BackColor = UiTheme.Card, Tag = "no-theme" };
        p.SetBounds(x, y, w, h);
        p.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, p.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        return p;
    }

    private static Button Big(string text, int x, int y, int w, int h, Color back, Color fore, float size)
    {
        var b = new Button
        {
            Text = text, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, BackColor = back, ForeColor = fore,
            Font = new Font(UiTheme.FontFamily, size, FontStyle.Bold), Cursor = Cursors.Hand, TabStop = false, Tag = "no-theme",
        };
        b.SetBounds(x, y, w, h);
        b.FlatAppearance.BorderSize = back == UiTheme.Card ? 1 : 0;
        b.FlatAppearance.BorderColor = UiTheme.Border;
        b.FlatAppearance.MouseDownBackColor = UiTheme.PrimaryLight;
        return b;
    }

    private Button Toggle(string text, int x, int y) => Big(text, x, y, 192, 76, UiTheme.Card, Ink, 14F);

    private static void StyleField(Label box, int x, int y, int w)
    {
        box.SetBounds(x, y, w, 56);
        box.AutoSize = false;
        box.BackColor = UiTheme.Card;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.TextAlign = ContentAlignment.MiddleLeft;
        box.Padding = new Padding(10, 0, 0, 0);
        box.Font = new Font(UiTheme.FontFamily, 20F, FontStyle.Bold);
        box.Cursor = Cursors.Hand;
        box.Tag = "no-theme";
    }

    // ---------- Xử lý ----------

    private void SetMethod(string method)
    {
        Method = method;
        foreach ((Button b, string m) in new[] { (_btnCash, "CASH"), (_btnTransfer, "TRANSFER"), (_btnDebt, "DEBT") })
        {
            bool on = m == method;
            b.BackColor = on ? UiTheme.Primary : UiTheme.Card;
            b.ForeColor = on ? Color.White : Ink;
            b.FlatAppearance.BorderSize = on ? 0 : 1;
        }

        if (method == "TRANSFER") _amount = _total.ToString("0", CultureInfo.InvariantCulture);
        else if (method == "DEBT") _amount = "";
        _lblAmountCaption.Text = method switch
        {
            "TRANSFER" => "SỐ TIỀN CHUYỂN KHOẢN (bằng tổng đơn)",
            "DEBT" => "KHÁCH TRẢ TRƯỚC (để trống = nợ toàn bộ)",
            _ => "TIỀN KHÁCH ĐƯA",
        };
        _quickRow.Visible = method == "CASH";
        // Ghi nợ: bắt buộc số điện thoại khách -> đổi nhãn, ẩn "Khách lẻ", chuyển bàn phím sang ô SĐT.
        bool debt = method == "DEBT";
        _phoneCaption.Text = debt ? "SỐ ĐIỆN THOẠI KHÁCH (bắt buộc khi ghi nợ)" : "SỐ ĐIỆN THOẠI KHÁCH (không bắt buộc)";
        _phoneCaption.ForeColor = debt ? UiTheme.Danger : UiTheme.MutedText;
        _btnClearPhone.Visible = !debt;
        if (debt && _customer == null) _phoneActive = true;
        _amountBox.Enabled = method != "TRANSFER";
        if (method == "TRANSFER" && !_phoneActive) SetActive(phone: false);
        Refresh2();
    }

    private void SetActive(bool phone)
    {
        _phoneActive = phone;
        Refresh2();
    }

    private void Press(string key)
    {
        if (!_phoneActive && Method == "TRANSFER") return;   // chuyển khoản luôn bằng tổng đơn
        ref string target = ref _phoneActive ? ref _phone : ref _amount;
        int max = _phoneActive ? 11 : 12;

        if (key == "C") target = "";
        else if (key == "⌫") { if (target.Length > 0) target = target[..^1]; }
        else if (_phoneActive && key == "000") { /* SĐT không dùng phím 000 */ }
        else if (target.Length + key.Length <= max)
        {
            if (!_phoneActive && target.Length == 0 && key.StartsWith('0')) { /* bỏ số 0 đầu ở ô tiền */ }
            else target += key;
        }

        if (_phoneActive)
        {
            if (_phone != _lookedUpPhone && _customer != null) { _customer = null; ShowCustomer(""); }
            if (_phone.Length >= 10 && _phone != _lookedUpPhone) _ = LookupAsync(force: false);
            else if (_phone.Length < 10) ShowCustomer("");
        }
        Refresh2();
    }

    private decimal AmountValue() =>
        decimal.TryParse(_amount, NumberStyles.None, CultureInfo.InvariantCulture, out decimal v) ? v : 0;

    private void Refresh2()
    {
        _phoneBox.Text = _phone.Length == 0 ? "Chạm để nhập" : FormatPhone(_phone);
        _phoneBox.Font = new Font(UiTheme.FontFamily, _phone.Length == 0 ? 14F : 20F, FontStyle.Bold);
        _phoneBox.ForeColor = _phone.Length == 0 ? UiTheme.MutedText : Ink;
        _amountBox.Text = _amount.Length == 0 ? "0 đ" : Money(AmountValue());
        _amountBox.ForeColor = Ink;

        _phoneBox.BackColor = _phoneActive ? UiTheme.PrimaryLight : UiTheme.Card;
        _amountBox.BackColor = !_phoneActive && Method != "TRANSFER" ? UiTheme.PrimaryLight : UiTheme.Card;

        decimal paid = AmountValue();
        switch (Method)
        {
            case "CASH":
                decimal diff = paid - _total;
                _lblChange.Text = _amount.Length == 0 ? "" : diff >= 0 ? $"Tiền thừa: {Money(diff)}" : $"Còn thiếu: {Money(-diff)}";
                _lblChange.ForeColor = diff >= 0 ? UiTheme.Success : UiTheme.Danger;
                break;
            case "DEBT":
                decimal owe = Math.Max(0, _total - paid);
                _lblChange.Text = paid > _total ? "Trả trước vượt tổng đơn" : $"Còn nợ: {Money(owe)}";
                _lblChange.ForeColor = paid > _total ? UiTheme.Danger : UiTheme.Warning;
                break;
            default:
                _lblChange.Text = "Khách chuyển đúng tổng đơn";
                _lblChange.ForeColor = UiTheme.Success;
                break;
        }
    }

    private async Task LookupAsync(bool force)
    {
        string phone = _phone;
        if (phone.Length < 9) { ShowCustomer(phone.Length == 0 ? "" : "Số điện thoại chưa đủ"); return; }
        if (!force && phone == _lookedUpPhone) return;
        _lookedUpPhone = phone;
        ShowCustomer("Đang tìm khách…");
        try
        {
            CustomerInfo? c = await _findByPhone(phone);
            if (phone != _phone) return;   // người dùng đã sửa số trong lúc chờ
            _customer = c;
            ShowCustomer(c == null ? "notfound" : "found");
        }
        catch (Exception ex)
        {
            ShowCustomer("Không tra được khách: " + ex.Message);
        }
    }

    private void ShowCustomer(string state)
    {
        bool notFound = state == "notfound";
        _txtNewName.Visible = notFound;
        _btnAddCustomer.Visible = notFound;

        if (state == "found" && _customer != null)
        {
            _lblCustomer.Text = $"Khách: {_customer.Name}" + (_customer.Debt > 0 ? $"   (đang nợ {Money(_customer.Debt)})" : "");
            _lblCustomer.ForeColor = UiTheme.Success;
        }
        else if (notFound)
        {
            _lblCustomer.Text = "Chưa có khách với số này. Nhập tên để lưu khách mới, hoặc bỏ qua.";
            _lblCustomer.ForeColor = UiTheme.Warning;
        }
        else if (state.Length == 0)
        {
            _lblCustomer.Text = "Khách lẻ (không lưu thông tin)";
            _lblCustomer.ForeColor = UiTheme.MutedText;
        }
        else
        {
            _lblCustomer.Text = state;
            _lblCustomer.ForeColor = UiTheme.MutedText;
        }
    }

    private async Task AddCustomerAsync()
    {
        string name = _txtNewName.Text.Trim();
        if (name.Length == 0) { _txtNewName.Focus(); return; }
        _btnAddCustomer.Enabled = false;
        try
        {
            CustomerInfo? c = await _addCustomer(name, _phone);
            if (c == null) { ShowCustomer("Không lưu được khách mới"); return; }
            _customer = c;
            _lookedUpPhone = _phone;
            ShowCustomer("found");
        }
        catch (Exception ex)
        {
            ShowCustomer("Không lưu được khách: " + ex.Message);
        }
        finally
        {
            _btnAddCustomer.Enabled = true;
        }
    }

    private async Task ConfirmAsync()
    {
        // Đã nhập đủ SĐT nhưng chưa tra thì tra trước khi chốt.
        if (_phone.Length >= 9 && _phone != _lookedUpPhone) await LookupAsync(force: true);

        decimal paid = Method == "TRANSFER" ? _total : AmountValue();
        string? error = Method switch
        {
            "CASH" when paid < _total => $"Khách đưa chưa đủ. Còn thiếu {Money(_total - paid)}.",
            "DEBT" when _customer == null => _phone.Length == 0
                ? "Ghi nợ bắt buộc nhập số điện thoại khách."
                : "Chưa có khách với số này. Nhập tên rồi bấm \"Lưu khách mới\" trước khi ghi nợ.",
            "DEBT" when paid > _total => "Tiền trả trước không được lớn hơn tổng đơn.",
            _ => null,
        };
        if (error != null)
        {
            MessageBox.Show(this, error, "Chưa thể thanh toán", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Chuyển khoản: hiện mã VietQR + đếm ngược, thu ngân xác nhận đã nhận tiền mới hoàn tất.
        if (Method == "TRANSFER")
        {
            using var qr = new QrPaymentDialog(_total);
            if (qr.ShowDialog(this) != DialogResult.OK) return;
        }

        Paid = paid;
        DialogResult = DialogResult.OK;
        Close();
    }

    private string Money(decimal v) => v.ToString("N0", _vi) + " đ";

    private static string FormatPhone(string p) =>
        p.Length switch
        {
            > 7 => $"{p[..4]} {p[4..7]} {p[7..]}",
            > 4 => $"{p[..4]} {p[4..]}",
            _ => p,
        };
}
