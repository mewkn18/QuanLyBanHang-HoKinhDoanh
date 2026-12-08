using System.Drawing.Printing;
using System.Globalization;
using System.Net.Sockets;
using System.Text.Json;
using Common;
using ProtocolMessage = Common.Message;

namespace ClientPOS;

public partial class POSForm : Form
{
    //Các kiểu này gom dữ liệu sản phẩm, dòng hàng và ảnh chụp giao dịch để dùng khi tính tiền/in hóa đơn.
    private sealed record Product(string Code, string Name, decimal Price, int Stock);
    private sealed record ReceiptLine(Product Product, int Quantity);
    private sealed record ReceiptSnapshot(string ReceiptNumber, string Employee, DateTime CreatedAt,
        IReadOnlyList<ReceiptLine> Lines, decimal Total, decimal Paid, decimal Change, string Note);
    private sealed record StockUpdate(JsonElement ProductId, int? NewQty);

    //Dữ liệu bên dưới chỉ để test, không phải dữ liệu từ database.
    private readonly List<Product> _products =
    [
        new("SP001", "Nước suối", 8000m, 30),
        new("SP002", "Cà phê lon", 12000m, 20),
        new("SP003", "Bánh quy", 15000m, 15),
        new("SP004", "Mì gói", 5000m, 40),
        new("SP005", "Sữa hộp", 10000m, 25),
    ];

    //Giỏ lưu mã sản phẩm và số lượng, các hóa đơn đã xử lý chỉ được giữ trong bộ nhớ của phiên chạy.
    private readonly Dictionary<string, int> _cart = [];
    private readonly List<ReceiptSnapshot> _completedSales = [];

    //Kết nối và token được chuyển từ LoginForm để nhận thông báo và gửi yêu cầu đăng xuất.
    private readonly TcpClient? _client;
    private readonly string _token;
    private readonly string _employee;
    private readonly CultureInfo _currencyCulture = CultureInfo.GetCultureInfo("vi-VN");
    private readonly CancellationTokenSource _networkCancellation = new();
    private readonly PrintDocument _invoiceDocument = new();
    private readonly Label _statusLabel = new();
    private ReceiptSnapshot? _receiptToPrint;
    private int _printLineIndex;

    public POSForm() : this(null, string.Empty, "")
    {
    }

    public POSForm(TcpClient? client, string token, string fullName)
    {
        InitializeComponent();
        _client = client;
        _token = token;
        _employee = fullName;

        Text = "Client POS";
        StartPosition = FormStartPosition.CenterScreen;
        label2.Text = fullName;
        label7.Text = "0";
        label11.Text = FormatMoney(0);
        label12.Text = FormatMoney(0);
        label5.Text = "GHI CHÚ";
        _statusLabel.AutoSize = false;
        _statusLabel.Location = new Point(15, 19);
        _statusLabel.Size = new Size(480, 28);
        _statusLabel.Text = _client is null
            ? "Chế độ thử: sản phẩm và tồn kho là dữ liệu minh họa."
            : "Đã đăng nhập; danh mục sản phẩm hiện là dữ liệu minh họa.";
        panel1.Controls.Add(_statusLabel);

        //Chỉ cho sửa số lượng trực tiếp trong giỏ, tránh người dùng vô tình thay đổi giá bán.
        dataGridView2.ReadOnly = false;
        dataGridView2.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        colGioSanPham.ReadOnly = true;
        colGioSoLuong.ReadOnly = false;
        colGioGia.ReadOnly = true;
        colGioTien.ReadOnly = true;

        //Nối các nút và ô nhập giao diện với thao tác xử lý POS tương ứng.
        btnThemVaoGio.Click += (_, _) => AddSelectedProduct();
        btnXoaSanPham.Click += (_, _) => RemoveSelectedCartProduct();
        btnXoaGio.Click += (_, _) => ClearCart();
        btnDangXuat.Click += async (_, _) => await LogoutAsync();
        btnThanhToan.Click += (_, _) => CompleteLocalSale();
        txtTimSanPham.TextChanged += (_, _) => ShowProducts();
        txtTimSanPham.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddSelectedProduct();
            }
        };
        txtKhachDua.TextChanged += (_, _) => UpdateChange();
        dataGridView1.CellDoubleClick += (_, _) => AddSelectedProduct();
        dataGridView2.CellValidating += ValidateCartQuantity;
        dataGridView2.CellEndEdit += CommitCartQuantity;
        _invoiceDocument.BeginPrint += (_, _) => _printLineIndex = 0;
        _invoiceDocument.PrintPage += PrintInvoicePage;
        //Bắt đầu đọc thông báo nền sau khi form hiện; dùng token hủy khi POS đóng.
        Shown += (_, _) =>
        {
            if (_client is not null)
                _ = ListenForServerMessagesAsync(_networkCancellation.Token);
        };

        ShowProducts();
        RefreshCart();
    }

    //Lọc theo mã/tên và trừ số lượng đã nằm trong giỏ để hiển thị lượng còn có thể chọn.
    private void ShowProducts()
    {
        string query = txtTimSanPham.Text.Trim();
        dataGridView1.Rows.Clear();
        foreach (Product product in _products.Where(p =>
                     p.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                     p.Code.Contains(query, StringComparison.CurrentCultureIgnoreCase)))
        {
            int inCart = _cart.TryGetValue(product.Code, out int quantity) ? quantity : 0;
            int available = Math.Max(0, product.Stock - inCart);
            int row = dataGridView1.Rows.Add(product.Code, product.Name,
                FormatMoney(product.Price), available);
            dataGridView1.Rows[row].Tag = product;
        }

        if (dataGridView1.Rows.Count > 0)
            dataGridView1.CurrentCell = dataGridView1.Rows[0].Cells[0];
    }

    //Dữ liệu Product gắn với từng dòng lưới, tránh phải suy ngược thông tin từ chuỗi hiển thị.
    private void AddSelectedProduct()
    {
        if (dataGridView1.CurrentRow?.Tag is not Product product)
        {
            MessageBox.Show("Chọn sản phẩm cần thêm vào giỏ.", "Chưa chọn sản phẩm",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int inCart = _cart.TryGetValue(product.Code, out int current) ? current : 0;
        if (inCart >= product.Stock)
        {
            MessageBox.Show("Số lượng trong giỏ đã đạt tồn kho hiện có.", "Không đủ tồn kho",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _cart[product.Code] = inCart + 1;
        RefreshCart();
    }

    private void RemoveSelectedCartProduct()
    {
        if (dataGridView2.CurrentRow?.Tag is not Product product)
        {
            MessageBox.Show("Chọn sản phẩm trong giỏ cần xóa.", "Chưa chọn sản phẩm",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _cart.Remove(product.Code);
        RefreshCart();
    }

    private void ClearCart()
    {
        _cart.Clear();
        txtKhachDua.Clear();
        RefreshCart();
    }

    //Vẽ lại dòng giỏ và đồng bộ số lượng, tổng tiền, tồn kho hiển thị sau mỗi thay đổi.
    private void RefreshCart()
    {
        dataGridView2.Rows.Clear();
        decimal total = 0;
        int itemCount = 0;

        foreach ((string code, int quantity) in _cart)
        {
            Product product = _products.Single(p => p.Code == code);
            decimal lineTotal = product.Price * quantity;
            total += lineTotal;
            itemCount += quantity;
            int row = dataGridView2.Rows.Add(product.Name, quantity,
                FormatMoney(product.Price), FormatMoney(lineTotal));
            dataGridView2.Rows[row].Tag = product;
        }

        label7.Text = itemCount.ToString(CultureInfo.CurrentCulture);
        label11.Text = FormatMoney(total);
        ShowProducts();
        UpdateChange();
    }

    //Chặn giá trị không phải số, nhỏ hơn 1 hoặc vượt tồn trước khi DataGridView chấp nhận chỉnh sửa.
    private void ValidateCartQuantity(object? sender, DataGridViewCellValidatingEventArgs e)
    {
        if (e.RowIndex < 0 || dataGridView2.Columns[e.ColumnIndex] != colGioSoLuong ||
            dataGridView2.Rows[e.RowIndex].Tag is not Product product)
            return;

        if (!int.TryParse(Convert.ToString(e.FormattedValue, CultureInfo.CurrentCulture), out int quantity) ||
            quantity < 1 || quantity > product.Stock)
        {
            e.Cancel = true;
            dataGridView2.Rows[e.RowIndex].ErrorText = $"Nhập số lượng từ 1 đến {product.Stock}.";
        }
        else
        {
            dataGridView2.Rows[e.RowIndex].ErrorText = string.Empty;
        }
    }

    private void CommitCartQuantity(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || dataGridView2.Rows[e.RowIndex].Tag is not Product product ||
            !int.TryParse(Convert.ToString(dataGridView2.Rows[e.RowIndex].Cells[colGioSoLuong.Index].Value,
                CultureInfo.CurrentCulture), out int quantity))
            return;

        _cart[product.Code] = quantity;
        RefreshCart();
    }

    //Tiền thừa được tính tức thời; giá trị âm báo số tiền khách đưa chưa đủ.
    private void UpdateChange()
    {
        decimal total = GetCartTotal();
        if (!decimal.TryParse(txtKhachDua.Text, NumberStyles.Number, _currencyCulture, out decimal paid))
        {
            label12.Text = txtKhachDua.Text.Length == 0 ? FormatMoney(0) : "Số tiền không hợp lệ";
            return;
        }

        label12.Text = FormatMoney(paid - total);
    }

    // Tính tổng từ giá hiện tại của danh mục và số lượng từng mã trong giỏ.
    private decimal GetCartTotal() => _cart.Sum(item =>
    {
        Product product = _products.Single(p => p.Code == item.Key);
        return product.Price * item.Value;
    });

    private void CompleteLocalSale()
    {
        //Kiểm tra đầu vào và tồn kho lại ở thời điểm thanh toán, không chỉ dựa vào lúc thêm hàng.
        if (_cart.Count == 0)
        {
            MessageBox.Show("Giỏ hàng đang trống.", "Chưa thể thanh toán",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!decimal.TryParse(txtKhachDua.Text, NumberStyles.Number, _currencyCulture, out decimal paid))
        {
            MessageBox.Show("Vui lòng nhập số tiền khách đưa hợp lệ.", "Số tiền không hợp lệ",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtKhachDua.Focus();
            return;
        }

        foreach ((string code, int quantity) in _cart)
        {
            Product product = _products.Single(p => p.Code == code);
            if (quantity > product.Stock)
            {
                MessageBox.Show($"Tồn kho hiện tại của {product.Name} không đủ số lượng trong giỏ.",
                    "Không đủ tồn kho", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        decimal total = GetCartTotal();
        if (paid < total)
        {
            MessageBox.Show("Số tiền khách đưa chưa đủ.", "Thiếu tiền",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        //Tạo mã duy nhất trong phiên chạy và chụp chi tiết giỏ trước khi xóa dữ liệu nhập.
        DateTime completedAt = DateTime.Now;
        string receiptNumber = $"POS-{completedAt:yyyyMMddHHmmss}-{_completedSales.Count + 1:D3}";
        ReceiptLine[] lines =
        [
            .. _cart.Select(item => new ReceiptLine(_products.Single(p => p.Code == item.Key), item.Value))
        ];
        _receiptToPrint = new ReceiptSnapshot(receiptNumber, _employee, completedAt, lines,
            total, paid, paid - total, txtGhiChu.Text.Trim());

        //Ghi nhận giao dịch và giảm tồn trong bộ nhớ của phiên POS; không đồng bộ lên server.
        _completedSales.Add(_receiptToPrint);
        foreach (ReceiptLine line in lines)
        {
            int productIndex = _products.FindIndex(product => product.Code == line.Product.Code);
            _products[productIndex] = _products[productIndex] with
            {
                Stock = _products[productIndex].Stock - line.Quantity
            };
        }

        _cart.Clear();
        txtKhachDua.Clear();
        txtGhiChu.Clear();
        RefreshCart();
        SetStatus($"Đã ghi nhận tạm giao dịch {receiptNumber}; chưa lưu lên server/database.");

        using var preview = new PrintPreviewDialog
        {
            Document = _invoiceDocument,
            Width = 1000,
            Height = 750,
            Text = "Hóa đơn - đã ghi nhận tạm trên ClientPOS"
        };
        preview.ShowDialog(this);
    }

    //Xác nhận/biên nhận giao dịch tạm trên client, không phải xác nhận từ server.
    private void PrintInvoicePage(object? sender, PrintPageEventArgs e)
    {
        //Dữ liệu hóa đơn lấy từ ảnh chụp giao dịch, nên không bị ảnh hưởng khi giỏ đã được làm trống.
        ReceiptSnapshot? receipt = _receiptToPrint;
        if (receipt is null)
            return;

        Graphics graphics = e.Graphics ?? throw new InvalidOperationException("Không có bề mặt đồ họa để in hóa đơn.");
        Rectangle bounds = e.MarginBounds;
        using var titleFont = new Font("Arial", 18, FontStyle.Bold);
        using var boldFont = new Font("Arial", 10, FontStyle.Bold);
        using var regularFont = new Font("Arial", 10, FontStyle.Regular);
        using var warningFont = new Font("Arial", 11, FontStyle.Bold);
        using var centered = new StringFormat { Alignment = StringAlignment.Center };
        using var rightAligned = new StringFormat { Alignment = StringAlignment.Far };

        float y = bounds.Top;
        graphics.DrawString("HÓA ĐƠN BÁN HÀNG", titleFont, Brushes.Black,
            new RectangleF(bounds.Left, y, bounds.Width, 32), centered);
        y += 38;
        graphics.DrawString("ĐÃ NHẬN TIỀN - GHI NHẬN TẠM TRÊN CLIENTPOS", warningFont, Brushes.DarkRed,
            new RectangleF(bounds.Left, y, bounds.Width, 24), centered);
        y += 34;
        graphics.DrawString($"Mã hóa đơn: {receipt.ReceiptNumber}", regularFont, Brushes.Black, bounds.Left, y);
        y += 22;
        graphics.DrawString($"Thời gian: {receipt.CreatedAt:dd/MM/yyyy HH:mm}", regularFont, Brushes.Black, bounds.Left, y);
        y += 22;
        graphics.DrawString($"Nhân viên: {receipt.Employee}", regularFont, Brushes.Black, bounds.Left, y);
        y += 30;

        float nameWidth = bounds.Width * 0.48f;
        float quantityWidth = bounds.Width * 0.12f;
        float priceWidth = bounds.Width * 0.20f;
        float amountWidth = bounds.Width - nameWidth - quantityWidth - priceWidth;
        graphics.DrawString("Sản phẩm", boldFont, Brushes.Black, bounds.Left, y);
        graphics.DrawString("SL", boldFont, Brushes.Black,
            new RectangleF(bounds.Left + nameWidth, y, quantityWidth, 20), centered);
        graphics.DrawString("Đơn giá", boldFont, Brushes.Black,
            new RectangleF(bounds.Left + nameWidth + quantityWidth, y, priceWidth, 20), rightAligned);
        graphics.DrawString("Thành tiền", boldFont, Brushes.Black,
            new RectangleF(bounds.Left + nameWidth + quantityWidth + priceWidth, y, amountWidth, 20), rightAligned);
        y += 24;
        graphics.DrawLine(Pens.Black, bounds.Left, y, bounds.Right, y);
        y += 8;

        //Nếu hóa đơn dài hơn một trang, giữ chỉ số dòng để tiếp tục in ở trang kế tiếp.
        while (_printLineIndex < receipt.Lines.Count)
        {
            ReceiptLine line = receipt.Lines[_printLineIndex];
            if (y + 28 > bounds.Bottom - 135)
            {
                e.HasMorePages = true;
                return;
            }

            graphics.DrawString(line.Product.Name, regularFont, Brushes.Black,
                new RectangleF(bounds.Left, y, nameWidth - 8, 24));
            graphics.DrawString(line.Quantity.ToString(CultureInfo.CurrentCulture), regularFont, Brushes.Black,
                new RectangleF(bounds.Left + nameWidth, y, quantityWidth, 24), centered);
            graphics.DrawString(FormatMoney(line.Product.Price), regularFont, Brushes.Black,
                new RectangleF(bounds.Left + nameWidth + quantityWidth, y, priceWidth, 24), rightAligned);
            graphics.DrawString(FormatMoney(line.Product.Price * line.Quantity), regularFont, Brushes.Black,
                new RectangleF(bounds.Left + nameWidth + quantityWidth + priceWidth, y, amountWidth, 24), rightAligned);
            y += 26;
            _printLineIndex++;
        }

        y += 8;
        graphics.DrawLine(Pens.Black, bounds.Left, y, bounds.Right, y);
        y += 14;
        DrawInvoiceTotal(graphics, boldFont, bounds, y, "Tổng cộng:", receipt.Total, rightAligned);
        y += 24;
        DrawInvoiceTotal(graphics, regularFont, bounds, y, "Khách đưa:", receipt.Paid, rightAligned);
        y += 24;
        DrawInvoiceTotal(graphics, regularFont, bounds, y, "Tiền thừa:", receipt.Change, rightAligned);
        y += 30;
        if (receipt.Note.Length > 0)
        {
            graphics.DrawString($"Ghi chú: {receipt.Note}", regularFont, Brushes.Black,
                new RectangleF(bounds.Left, y, bounds.Width, 45));
            y += 48;
        }
        graphics.DrawString("Giao dịch này chưa được lưu lên server/database.", regularFont, Brushes.DarkRed,
            new RectangleF(bounds.Left, y, bounds.Width, 30));
        e.HasMorePages = false;
    }

    private void DrawInvoiceTotal(Graphics graphics, Font font, Rectangle bounds, float y, string caption,
        decimal amount, StringFormat rightAligned)
    {
        graphics.DrawString(caption, font, Brushes.Black, bounds.Left, y);
        graphics.DrawString(FormatMoney(amount), font, Brushes.Black,
            new RectangleF(bounds.Left, y, bounds.Width, 20), rightAligned);
    }

    private async Task ListenForServerMessagesAsync(CancellationToken cancellationToken)
    {
        //Một luồng đọc duy nhất sở hữu NetworkStream để nhận các thông báo server đẩy xuống.
        try
        {
            NetworkStream stream = _client!.GetStream();
            while (!cancellationToken.IsCancellationRequested)
            {
                ProtocolMessage? message = await FrameCodec.ReadAsync(stream, cancellationToken);
                if (message is null)
                {
                    SetStatus("Server đã đóng kết nối. POS vẫn đang dùng dữ liệu minh họa.");
                    return;
                }

                if (message.Type == MessageTypes.StockUpdated)
                {
                    //Đọc mạng chạy nền, vì vậy chuyển cập nhật giao diện về UI thread của WinForms.
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke(new Action(() => ApplyStockUpdate(message)));
                }
                else if (message.Type == MessageTypes.Error)
                {
                    string error = message.Data?.ToString() ?? "Server trả về lỗi không xác định.";
                    SetStatus($"Server báo lỗi: {error}");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            if (!cancellationToken.IsCancellationRequested)
                SetStatus($"Mất kết nối server: {ex.Message}");
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private void ApplyStockUpdate(ProtocolMessage message)
    {
        //Server gửi { productId, newQty }, kiểm tra dữ liệu trước khi sửa danh mục đang hiển thị.
        StockUpdate? update;
        try
        {
            update = message.GetData<StockUpdate>();
        }
        catch (JsonException ex)
        {
            SetStatus($"Không đọc được thông báo tồn kho: {ex.Message}");
            return;
        }

        if (update is null || update.NewQty is null or < 0 ||
            update.ProductId.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            SetStatus("Thông báo STOCK_UPDATED thiếu mã sản phẩm hoặc tồn kho hợp lệ.");
            return;
        }

        string productId = update.ProductId.ValueKind switch
        {
            JsonValueKind.String => update.ProductId.GetString() ?? string.Empty,
            JsonValueKind.Number => update.ProductId.GetRawText(),
            _ => string.Empty
        };
        int productIndex = _products.FindIndex(product => product.Code == productId);
        if (productIndex < 0)
        {
            SetStatus($"Nhận cập nhật tồn kho cho mã {productId}, nhưng không có mã này trong danh sách POS.");
            return;
        }

        Product current = _products[productIndex];
        int newQuantity = update.NewQty.Value;
        _products[productIndex] = current with { Stock = newQuantity };
        RefreshCart();
        SetStatus($"Đã nhận STOCK_UPDATED: {current.Name} còn {newQuantity}. Danh mục POS hiện là dữ liệu minh họa.");
    }

    private async Task LogoutAsync()
    {
        //Gửi LOGOUT trên phiên đã xác thực rồi đóng form kể cả khi kết nối server đã lỗi.
        btnDangXuat.Enabled = false;
        try
        {
            if (_client is { Connected: true } && !string.IsNullOrWhiteSpace(_token))
            {
                ProtocolMessage request = ProtocolMessage.Create(MessageTypes.Logout, token: _token);
                request.RequestId = Guid.NewGuid().ToString("N");
                await FrameCodec.WriteAsync(_client.GetStream(), request);
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            MessageBox.Show($"Không gửi được yêu cầu đăng xuất đến server: {ex.Message}\nCửa sổ POS vẫn sẽ đóng.",
                "Lỗi đăng xuất", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            Close();
        }
    }

    private void SetStatus(string text)
    {
        //Các thông báo từ luồng mạng phải cập nhật Label qua Invoke để tránh lỗi cross-thread.
        if (IsDisposed)
            return;

        if (InvokeRequired)
        {
            if (IsHandleCreated)
                BeginInvoke(new Action(() => SetStatus(text)));
            return;
        }

        _statusLabel.Text = text;
    }

    private string FormatMoney(decimal amount) => $"{amount.ToString("N0", _currencyCulture)} đ";

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        //Dừng đọc nền và giải phóng socket, máy in khi nhân viên đóng/đăng xuất khỏi POS.
        _networkCancellation.Cancel();
        _client?.Dispose();
        _invoiceDocument.Dispose();
        _networkCancellation.Dispose();
        base.OnFormClosed(e);
    }
}
