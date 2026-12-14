using System.Drawing.Printing;
using System.Globalization;
using QLBH.Ui;

namespace ClientPOS;

/// <summary>
/// In ấn kiểu máy in nhiệt 80mm:
///  - Hóa đơn bán hàng (thay mẫu A4 cũ), có tên cửa hàng, khách hàng, từng món "SL x đơn giá", tổng tiền lớn.
///  - Phiếu kết ca giữa ngày / cuối ngày.
/// Nút "Kết ca" trên thanh tiêu đề POS mở ShiftDialog.
/// </summary>
public partial class POSForm
{
    private readonly Button _btnShift = new() { Text = "Kết ca" };
    private readonly PrintDocument _shiftDoc = new();
    private ShiftDialog.ClosedDto? _shiftToPrint;
    private string? _lastCustomerName, _lastCustomerPhone;

    private void SetupPrinting()
    {
        // Hóa đơn: thay hàm vẽ A4 cũ bằng mẫu 80mm
        _invoiceDocument.PrintPage -= PrintInvoicePage;
        _invoiceDocument.PrintPage += PrintReceipt80;
        _invoiceDocument.BeginPrint += (_, _) =>
            ReceiptWriter.SetupRoll(_invoiceDocument, 360 + (_receiptToPrint?.Lines.Count ?? 0) * 32);
        _shiftDoc.PrintPage += PrintShift80;
        _shiftDoc.BeginPrint += (_, _) => ReceiptWriter.SetupRoll(_shiftDoc, 560);

        // Nút Kết ca trên thanh tiêu đề
        _btnShift.FlatStyle = FlatStyle.Flat;
        _btnShift.UseVisualStyleBackColor = false;
        _btnShift.BackColor = Color.White;
        _btnShift.ForeColor = UiTheme.PrimaryDark;
        _btnShift.Font = new Font(UiTheme.FontFamily, 11F, FontStyle.Bold);
        _btnShift.FlatAppearance.BorderSize = 0;
        _btnShift.Cursor = Cursors.Hand;
        _btnShift.TabStop = false;
        _btnShift.Tag = "no-theme";
        panel1.Controls.Add(_btnShift);
        _btnShift.Click += async (_, _) => await OpenShiftAsync();
    }

    private async Task OpenShiftAsync()
    {
        if (_networkClient is null) return;
        if (_cart.Count > 0 &&
            MessageBox.Show(this, "Giỏ hàng còn sản phẩm chưa thanh toán. Vẫn kết ca?", "Kết ca",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        using var dlg = new ShiftDialog(_networkClient);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.Result is not { } closed) return;

        _shiftToPrint = closed;
        using (var preview = new PrintPreviewDialog
               {
                   Document = _shiftDoc, Width = 520, Height = 860,
                   Text = closed.Type == "END" ? "Phiếu kết ca cuối ngày" : "Phiếu kết ca giữa ngày",
               })
        {
            preview.ShowDialog(this);
        }

        UiTheme.ShowToast("Đã kết ca", $"Ca #{closed.ShiftId}: {closed.OrderCount} đơn, tiền két {ReceiptWriter.Money(closed.CountedCash)} đ", UiTheme.Primary);
        if (closed.Type == "END" &&
            MessageBox.Show(this, "Đã kết ca cuối ngày. Đăng xuất khỏi máy bán hàng?", "Kết ca",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            await LogoutAsync();
        }
        await Task.CompletedTask;
    }

    private void PrintReceipt80(object? sender, PrintPageEventArgs e)
    {
        ReceiptSnapshot? r = _receiptToPrint;
        if (r is null || e.Graphics is null) return;
        var store = StoreInfo.Load();
        var w = new ReceiptWriter(e.Graphics, e.MarginBounds.Left, e.MarginBounds.Top, e.MarginBounds.Width);

        w.Center(store.Name, title: true);
        w.Center(store.Address, small: true);
        w.Center("ĐT: " + store.Phone, small: true);
        w.Space(4);
        w.Center("HÓA ĐƠN BÁN HÀNG", bold: true);
        w.Center($"Số: {r.ReceiptNumber}   ·   {r.CreatedAt:dd/MM/yyyy HH:mm}", small: true);
        w.Divider();
        w.Row("Thu ngân", r.Employee);
        if (!string.IsNullOrEmpty(_lastCustomerName))
            w.Row("Khách hàng", _lastCustomerName + (string.IsNullOrEmpty(_lastCustomerPhone) ? "" : " - " + _lastCustomerPhone));
        else if (r.CustomerId is int id)
            w.Row("Khách hàng", "Mã " + id.ToString(CultureInfo.InvariantCulture));
        w.Divider();

        int i = 1;
        foreach (ReceiptLine line in r.Lines)
        {
            w.Text($"{i++}. {line.Product.Name}", bold: true);
            w.Row($"     {line.Quantity} x {ReceiptWriter.Money(line.Product.Price)}", ReceiptWriter.Money(line.Product.Price * line.Quantity));
        }
        w.Divider();
        w.Row("TỔNG CỘNG", ReceiptWriter.Money(r.Total) + " đ", big: true);
        w.Space(2);
        w.Row("Hình thức", r.PaymentMethod);
        string paidCaption = r.PaymentMethod switch { "Tiền mặt" => "Khách đưa", "Chuyển khoản" => "Đã chuyển khoản", _ => "Trả trước" };
        w.Row(paidCaption, ReceiptWriter.Money(r.Paid));
        if (r.Debt > 0) w.Row("CÒN NỢ", ReceiptWriter.Money(r.Debt), bold: true);
        else if (r.Change > 0) w.Row("Tiền thừa trả khách", ReceiptWriter.Money(r.Change));
        if (r.Note.Length > 0) { w.Space(2); w.Text("Ghi chú: " + r.Note); }
        w.Divider();
        w.Center("Cảm ơn quý khách - Hẹn gặp lại!", bold: true);
        w.Center("Hàng đã mua vui lòng kiểm tra trước khi rời quầy", small: true);
        e.HasMorePages = false;
    }

    private void PrintShift80(object? sender, PrintPageEventArgs e)
    {
        ShiftDialog.ClosedDto? s = _shiftToPrint;
        if (s is null || e.Graphics is null) return;
        var store = StoreInfo.Load();
        var w = new ReceiptWriter(e.Graphics, e.MarginBounds.Left, e.MarginBounds.Top, e.MarginBounds.Width);
        string M(decimal v) => ReceiptWriter.Money(v) + " đ";

        w.Center(store.Name, title: true);
        w.Space(2);
        w.Center(s.Type == "END" ? "PHIẾU KẾT CA CUỐI NGÀY" : "PHIẾU KẾT CA GIỮA NGÀY", bold: true);
        w.Center($"Số ca: #{s.ShiftId}", small: true);
        w.Divider();
        w.Row("Thu ngân", s.Cashier);
        w.Row("Bắt đầu ca", s.From.ToString("HH:mm  dd/MM/yyyy"));
        w.Row("Kết thúc ca", s.To.ToString("HH:mm  dd/MM/yyyy"));
        w.Divider();
        w.Text("DOANH THU TRONG CA", bold: true);
        w.Row("Số hóa đơn", s.OrderCount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")));
        w.Row("Tổng doanh thu", M(s.Revenue), bold: true);
        w.Row("  - Tiền mặt", M(s.Cash));
        w.Row("  - Chuyển khoản", M(s.Transfer));
        w.Row("  - Ghi nợ (chưa thu)", M(s.Debt));
        w.Divider();
        w.Text("TIỀN TRONG KÉT", bold: true);
        w.Row("Tiền đầu ca", M(s.OpeningCash));
        w.Row("+ Tiền mặt thu trong ca", M(s.Cash));
        w.Row("= Tiền két dự kiến", M(s.ExpectedCash), bold: true);
        w.Row("Tiền đếm thực tế", M(s.CountedCash), bold: true);
        w.Row(s.Difference == 0 ? "Chênh lệch" : s.Difference > 0 ? "Chênh lệch (DƯ)" : "Chênh lệch (THIẾU)",
            (s.Difference > 0 ? "+" : "") + M(s.Difference), big: true);
        if (!string.IsNullOrEmpty(s.Note)) { w.Space(2); w.Text("Ghi chú: " + s.Note); }
        w.Divider();
        w.Space(18);
        w.Row("Thu ngân ký", "Quản lý ký", bold: true);
        w.Space(40);
        w.Center($"In lúc {DateTime.Now:HH:mm dd/MM/yyyy}", small: true);
        e.HasMorePages = false;
    }
}
