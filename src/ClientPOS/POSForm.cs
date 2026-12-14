using System.Drawing.Printing;
using System.Globalization;
using System.Text.Json;
using Common;
using Common.Networking;
using ProtocolMessage = Common.Message;

namespace ClientPOS;

public partial class POSForm : Form
{
    //Các kiểu dữ liệu khớp GET_PRODUCTS và được dùng khi tính tiền/in hóa đơn.
    private sealed record Product(int ProductId, string? Barcode, string Name, string Unit,
        decimal ImportPrice, decimal Price, int Stock, int MinStock, bool IsDiscontinued);
    private sealed record ProductListReply(List<Product>? Items);
    private sealed record PaymentMethodChoice(string Label, string Method);
    private sealed record ReceiptLine(Product Product, int Quantity);
    private sealed record ReceiptSnapshot(string ReceiptNumber, string Employee, DateTime CreatedAt,
        IReadOnlyList<ReceiptLine> Lines, decimal Total, decimal Paid, decimal Change, decimal Debt,
        int? CustomerId, string PaymentMethod, string Note);
    private sealed record OrderReply(int OrderId, decimal Total, decimal Paid, decimal Debt, List<OrderLineReply>? Items);
    private sealed record OrderLineReply(int ProductId, string Name, int Quantity, decimal Price, decimal Amount);
    private sealed record ErrorReply(string? Code, string? Message);
    private sealed record StockUpdate(JsonElement ProductId, int? NewQty);

    private readonly List<Product> _products = [];

    //Giỏ lưu productId và số lượng; hóa đơn đã xử lý chỉ được giữ trong phiên chạy.
    private readonly Dictionary<int, int> _cart = [];
    private readonly List<ReceiptSnapshot> _completedSales = [];

    //Phiên kết nối đã đăng nhập được chuyển từ LoginForm, NetworkClient tự quản lý socket và token.
    private readonly NetworkClient? _networkClient;
    private readonly string _employee;
    private readonly CultureInfo _currencyCulture = CultureInfo.GetCultureInfo("vi-VN");
    private readonly PrintDocument _invoiceDocument = new();
    private readonly Label _statusLabel = new();
    private ReceiptSnapshot? _receiptToPrint;
    private int _printLineIndex;

    public POSForm() : this(null, "")
    {
    }

    public POSForm(NetworkClient? networkClient, string fullName)
    {
        InitializeComponent();
        _networkClient = networkClient;
        _employee = fullName;

        Text = "Client POS";
        StartPosition = FormStartPosition.CenterScreen;
        label2.Text = fullName;
        label7.Text = "0";
        label11.Text = FormatMoney(0);
        label12.Text = FormatMoney(0);
        label5.Text = "GHI CHÚ";
        cboPaymentMethod.DataSource = new[]
        {
            new PaymentMethodChoice("Tiền mặt", "CASH"),
            new PaymentMethodChoice("Chuyển khoản", "TRANSFER"),
            new PaymentMethodChoice("Ghi nợ", "DEBT")
        };
        cboPaymentMethod.DisplayMember = nameof(PaymentMethodChoice.Label);
        _statusLabel.AutoSize = false;
        _statusLabel.Location = new Point(15, 19);
        _statusLabel.Size = new Size(480, 28);
        _statusLabel.Text = _networkClient is null
            ? "Chế độ thiết kế: kết nối server chưa được cung cấp."
            : "Đang tải danh sách sản phẩm từ server...";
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
        btnThanhToan.Click += async (_, _) => await OpenCheckoutAsync();   // POSForm.Touch.cs: màn hình thanh toán cảm ứng
        txtTimSanPham.TextChanged += (_, _) => ShowProducts();
        txtTimSanPham.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                HandleScanEnter();   // POSForm.Touch.cs: quét mã vạch -> vào giỏ, hiện tên món vừa quét
            }
        };
        txtKhachDua.TextChanged += (_, _) => UpdateChange();
        txtCustomerId.KeyPress += (_, e) =>
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                e.Handled = true;
        };
        cboPaymentMethod.SelectedIndexChanged += (_, _) => UpdatePaymentControls();
        dataGridView1.CellDoubleClick += (_, _) => AddSelectedProduct();
        dataGridView2.CellValidating += ValidateCartQuantity;
        dataGridView2.CellEndEdit += CommitCartQuantity;
        _invoiceDocument.BeginPrint += (_, _) => _printLineIndex = 0;
        _invoiceDocument.PrintPage += PrintInvoicePage;
        //NetworkClient đã có luồng nhận riêng, POS chỉ đăng ký sự kiện nhận push từ server.
        if (_networkClient is not null)
        {
            _networkClient.PushMessageReceived += HandlePushMessage;
            Shown += async (_, _) => await LoadProductsAsync();
        }

        SetupTouchPos();   // POSForm.Touch.cs: chế độ máy quét + màn hình cảm ứng
        SetupPrinting();   // POSForm.Print.cs: hóa đơn khổ 80mm + nút Kết ca
        UpdatePaymentControls();
        ShowProducts();
        RefreshCart();
    }

    private void UpdatePaymentControls()
    {
        bool isDebt = (cboPaymentMethod.SelectedItem as PaymentMethodChoice)?.Method == "DEBT";
        label15.Visible = isDebt;
        txtCustomerId.Visible = isDebt;
        label9.Text = isDebt ? "Trả trước:" :
            (cboPaymentMethod.SelectedItem as PaymentMethodChoice)?.Method == "TRANSFER" ? "Đã nhận:" : "Khách đưa:";
        label10.Text = isDebt ? "Còn nợ:" : "Tiền thừa:";
        UpdateChange();
    }

    // Gửi GET_PRODUCTS, kiểm tra PRODUCT_LIST.items rồi thay danh mục hiển thị bằng dữ liệu server.
    private async Task LoadProductsAsync()
    {
        if (_networkClient is null || !_networkClient.IsConnected)
        {
            SetStatus("Không có kết nối server để tải danh sách sản phẩm.");
            MessageBox.Show("Không có kết nối server để tải danh sách sản phẩm.", "Lỗi tải sản phẩm",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        try
        {
            ProtocolMessage reply = await _networkClient.SendRequestAsync(MessageTypes.GetProducts);
            if (reply.Type == MessageTypes.Error)
            {
                ErrorReply error = reply.GetData<ErrorReply>() ?? new ErrorReply(null, null);
                string message = error.Message ?? "Server từ chối tải danh sách sản phẩm.";
                SetStatus(message);
                MessageBox.Show(message, $"Không thể tải sản phẩm ({error.Code ?? "ERROR"})",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (reply.Type != MessageTypes.ProductList)
                throw new InvalidDataException($"Phản hồi không hợp lệ khi tải sản phẩm: {reply.Type}");

            ProductListReply response = reply.GetData<ProductListReply>()
                ?? throw new InvalidDataException("PRODUCT_LIST không có dữ liệu.");
            if (response.Items is null)
                throw new InvalidDataException("PRODUCT_LIST thiếu danh sách items.");

            HashSet<int> productIds = [];
            foreach (Product product in response.Items)
            {
                if (product.ProductId <= 0 || !productIds.Add(product.ProductId) ||
                    string.IsNullOrWhiteSpace(product.Name) || product.Price < 0 || product.Stock < 0 ||
                    product.MinStock < 0)
                    throw new InvalidDataException("Danh sách sản phẩm chứa dữ liệu không hợp lệ.");
            }

            _products.Clear();
            _products.AddRange(response.Items);
            ShowProducts();
            SetStatus($"Đã tải {_products.Count} sản phẩm từ server.");
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException or
                                   JsonException or OperationCanceledException)
        {
            if (IsDisposed)
                return;

            SetStatus($"Không tải được danh sách sản phẩm: {ex.Message}");
            MessageBox.Show($"Không tải được danh sách sản phẩm: {ex.Message}", "Lỗi tải sản phẩm",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    //Lọc theo barcode/tên, loại sản phẩm ngừng bán và trừ số lượng đã nằm trong giỏ.
    private void ShowProducts()
    {
        string query = txtTimSanPham.Text.Trim();
        dataGridView1.Rows.Clear();
        foreach (Product product in _products.Where(p => !p.IsDiscontinued &&
                     (p.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                      (p.Barcode?.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false))))
        {
            int inCart = _cart.TryGetValue(product.ProductId, out int quantity) ? quantity : 0;
            int available = Math.Max(0, product.Stock - inCart);
            string barcode = product.Barcode ?? product.ProductId.ToString(CultureInfo.InvariantCulture);
            int row = dataGridView1.Rows.Add(barcode, product.Name,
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

        int inCart = _cart.TryGetValue(product.ProductId, out int current) ? current : 0;
        if (product.IsDiscontinued || inCart >= product.Stock)
        {
            MessageBox.Show("Số lượng trong giỏ đã đạt tồn kho hiện có.", "Không đủ tồn kho",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _cart[product.ProductId] = inCart + 1;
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

        _cart.Remove(product.ProductId);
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

        foreach ((int productId, int quantity) in _cart)
        {
            Product product = _products.Single(p => p.ProductId == productId);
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

        _cart[product.ProductId] = quantity;
        RefreshCart();
    }

    //Cập nhật tiền thừa cho CASH/TRANSFER hoặc số còn nợ cho DEBT.
    private void UpdateChange()
    {
        decimal total = GetCartTotal();
        bool isDebt = (cboPaymentMethod.SelectedItem as PaymentMethodChoice)?.Method == "DEBT";
        if (isDebt && string.IsNullOrWhiteSpace(txtKhachDua.Text))
        {
            label12.Text = FormatMoney(total);
            return;
        }

        if (!decimal.TryParse(txtKhachDua.Text, NumberStyles.Number, _currencyCulture, out decimal paid))
        {
            label12.Text = txtKhachDua.Text.Length == 0 ? FormatMoney(0) : "Số tiền không hợp lệ";
            return;
        }

        label12.Text = FormatMoney(isDebt ? total - paid : paid - total);
    }

    // Tính tổng từ giá hiện tại của danh mục và số lượng từng mã trong giỏ.
    private decimal GetCartTotal() => _cart.Sum(item =>
    {
        Product product = _products.Single(p => p.ProductId == item.Key);
        return product.Price * item.Value;
    });

    private async Task CompleteSaleAsync()
    {
        //Kiểm tra đầu vào cục bộ trước khi gửi đơn, server vẫn là nơi xác nhận tồn kho và giá cuối cùng.
        if (_cart.Count == 0)
        {
            MessageBox.Show("Giỏ hàng đang trống.", "Chưa thể thanh toán",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        PaymentMethodChoice? paymentMethod = cboPaymentMethod.SelectedItem as PaymentMethodChoice;
        if (paymentMethod is null)
        {
            MessageBox.Show("Vui lòng chọn hình thức thanh toán.", "Thiếu hình thức thanh toán",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int? customerId = null;
        if (paymentMethod.Method == "DEBT")
        {
            if (!int.TryParse(txtCustomerId.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedCustomerId) ||
                parsedCustomerId <= 0)
            {
                MessageBox.Show("Ghi nợ bắt buộc phải nhập mã khách hàng hợp lệ.", "Chưa chọn khách hàng",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtCustomerId.Focus();
                return;
            }

            customerId = parsedCustomerId;
        }
        else if (int.TryParse(txtCustomerId.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int optionalCustomerId) &&
                 optionalCustomerId > 0)
        {
            // Tiền mặt / chuyển khoản: khách có nhập SĐT thì vẫn gắn đơn cho khách đó.
            customerId = optionalCustomerId;
        }

        decimal paid;
        if (paymentMethod.Method == "DEBT" && string.IsNullOrWhiteSpace(txtKhachDua.Text))
        {
            paid = 0;
        }
        else if (!decimal.TryParse(txtKhachDua.Text, NumberStyles.Number, _currencyCulture, out paid))
        {
            MessageBox.Show("Vui lòng nhập số tiền hợp lệ.", "Số tiền không hợp lệ",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtKhachDua.Focus();
            return;
        }

        foreach ((int productId, int quantity) in _cart)
        {
            Product product = _products.Single(p => p.ProductId == productId);
            if (product.IsDiscontinued || quantity > product.Stock)
            {
                MessageBox.Show($"Tồn kho hiện tại của {product.Name} không đủ số lượng trong giỏ.",
                    "Không đủ tồn kho", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        decimal total = GetCartTotal();
        if (paid < 0 || (paymentMethod.Method == "DEBT" && paid > total))
        {
            MessageBox.Show("Tiền trả trước phải nằm trong khoảng từ 0 đến tổng đơn hàng.", "Số tiền không hợp lệ",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtKhachDua.Focus();
            return;
        }

        if (paymentMethod.Method != "DEBT" && paid < total)
        {
            MessageBox.Show("Số tiền khách thanh toán chưa đủ.", "Thiếu tiền",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtKhachDua.Focus();
            return;
        }

        if (paymentMethod.Method == "TRANSFER" && paid != total)
        {
            MessageBox.Show("Số tiền chuyển khoản phải bằng đúng tổng đơn hàng.", "Số tiền không hợp lệ",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtKhachDua.Focus();
            return;
        }

        if (_networkClient is null || !_networkClient.IsConnected)
        {
            MessageBox.Show("Chưa kết nối server. Không thể gửi đơn hàng.", "Mất kết nối",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        //Gửi ID số của sản phẩm, server tự lấy tên, giá và kiểm tra tồn kho trong database.
        var items = _cart.Select(item => new { productId = item.Key, quantity = item.Value }).ToArray();

        btnThanhToan.Enabled = false;
        try
        {
            ProtocolMessage reply = await _networkClient.SendRequestAsync(MessageTypes.CreateOrder, new
            {
                items,
                paymentMethod = paymentMethod.Method,
                customerId,
                paidAmount = paymentMethod.Method == "DEBT" ? paid : 0
            });

            if (reply.Type == MessageTypes.Error)
            {
                ShowOrderError(reply);
                return;
            }

            if (reply.Type != MessageTypes.OrderOk)
                throw new InvalidDataException($"Phản hồi không hợp lệ khi tạo đơn: {reply.Type}");

            CreateReceiptFromServerReply(reply, paymentMethod.Method, customerId, paid);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException or JsonException)
        {
            MessageBox.Show($"Không gửi/nhận được kết quả tạo đơn: {ex.Message}", "Lỗi thanh toán",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed)
                btnThanhToan.Enabled = true;
        }
    }

    private void ShowOrderError(ProtocolMessage reply)
    {
        ErrorReply error = reply.GetData<ErrorReply>() ?? new ErrorReply(null, null);
        string message = error.Message ?? "Server từ chối tạo đơn hàng.";
        if (error.Code == "OUT_OF_STOCK")
        {
            MessageBox.Show(message, "Hết hàng / tồn kho thay đổi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            SetStatus(message);
            return;
        }

        MessageBox.Show(message, $"Không thể thanh toán ({error.Code ?? "ERROR"})",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void CreateReceiptFromServerReply(ProtocolMessage reply, string paymentMethod, int? customerId,
        decimal amountReceived)
    {
        OrderReply order = reply.GetData<OrderReply>()
            ?? throw new InvalidDataException("ORDER_OK không có dữ liệu đơn hàng.");
        if (order.OrderId <= 0 || order.Items is not { Count: > 0 })
            throw new InvalidDataException("ORDER_OK thiếu mã đơn hoặc chi tiết sản phẩm.");

        //Chi tiết và giá trên hóa đơn lấy từ ORDER_OK để khớp dữ liệu server đã lưu.
        ReceiptLine[] lines = order.Items.Select(item =>
        {
            Product? known = _products.FirstOrDefault(product => product.ProductId == item.ProductId);
            Product product = known is not null
                ? known with { Name = item.Name, Price = item.Price }
                : new Product(item.ProductId, null, item.Name, string.Empty, 0, item.Price, 0, 0, false);
            return new ReceiptLine(product, item.Quantity);
        }).ToArray();
        decimal change = paymentMethod == "CASH" ? amountReceived - order.Total : 0;
        decimal amountPaid = paymentMethod == "CASH" ? amountReceived : order.Paid;
        string paymentLabel = paymentMethod switch
        {
            "CASH" => "Tiền mặt",
            "TRANSFER" => "Chuyển khoản",
            "DEBT" => "Ghi nợ",
            _ => paymentMethod
        };
        _receiptToPrint = new ReceiptSnapshot($"HD-{order.OrderId}", _employee, DateTime.Now,
            lines, order.Total, amountPaid, change, order.Debt, customerId, paymentLabel, txtGhiChu.Text.Trim());
        _completedSales.Add(_receiptToPrint);

        //Không tự trừ tồn ở client, server phát STOCK_UPDATED sau khi commit đơn.
        _cart.Clear();
        txtKhachDua.Clear();
        txtCustomerId.Clear();
        txtGhiChu.Clear();
        RefreshCart();
        SetStatus($"Server đã ghi nhận đơn hàng #{order.OrderId}.");

        using var preview = new PrintPreviewDialog
        {
            Document = _invoiceDocument,
            Width = 520,
            Height = 860,
            Text = $"Hóa đơn #{order.OrderId} - đã xác nhận từ server"
        };
        preview.ShowDialog(this);
    }

    //In chi tiết hóa đơn chỉ sau khi server đã trả ORDER_OK.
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
        graphics.DrawString("ĐƠN HÀNG ĐÃ ĐƯỢC SERVER XÁC NHẬN", warningFont, Brushes.DarkGreen,
            new RectangleF(bounds.Left, y, bounds.Width, 24), centered);
        y += 34;
        graphics.DrawString($"Mã hóa đơn: {receipt.ReceiptNumber}", regularFont, Brushes.Black, bounds.Left, y);
        y += 22;
        graphics.DrawString($"Thời gian: {receipt.CreatedAt:dd/MM/yyyy HH:mm}", regularFont, Brushes.Black, bounds.Left, y);
        y += 22;
        graphics.DrawString($"Nhân viên: {receipt.Employee}", regularFont, Brushes.Black, bounds.Left, y);
        y += 22;
        graphics.DrawString($"Thanh toán: {receipt.PaymentMethod}", regularFont, Brushes.Black, bounds.Left, y);
        y += 22;
        if (receipt.CustomerId is int customerId)
        {
            graphics.DrawString($"Mã khách hàng: {customerId}", regularFont, Brushes.Black, bounds.Left, y);
            y += 22;
        }
        y += 8;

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
        string paidCaption = receipt.PaymentMethod switch
        {
            "Tiền mặt" => "Khách đưa:",
            "Chuyển khoản" => "Đã chuyển:",
            _ => "Đã trả trước:"
        };
        DrawInvoiceTotal(graphics, regularFont, bounds, y, paidCaption, receipt.Paid, rightAligned);
        y += 24;
        if (receipt.Debt > 0)
        {
            DrawInvoiceTotal(graphics, boldFont, bounds, y, "Còn nợ:", receipt.Debt, rightAligned);
            y += 24;
        }
        else
        {
            DrawInvoiceTotal(graphics, regularFont, bounds, y, "Tiền thừa:", receipt.Change, rightAligned);
            y += 24;
        }
        y += 6;
        if (receipt.Note.Length > 0)
        {
            graphics.DrawString($"Ghi chú: {receipt.Note}", regularFont, Brushes.Black,
                new RectangleF(bounds.Left, y, bounds.Width, 45));
            y += 48;
        }
        e.HasMorePages = false;
    }

    private void DrawInvoiceTotal(Graphics graphics, Font font, Rectangle bounds, float y, string caption,
        decimal amount, StringFormat rightAligned)
    {
        graphics.DrawString(caption, font, Brushes.Black, bounds.Left, y);
        graphics.DrawString(FormatMoney(amount), font, Brushes.Black,
            new RectangleF(bounds.Left, y, bounds.Width, 20), rightAligned);
    }

    private void HandlePushMessage(ProtocolMessage message)
    {
        //NetworkClient đọc socket ở nền, đưa xử lý push về thread giao diện WinForms.
        if (IsDisposed || !IsHandleCreated)
            return;

        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => HandlePushMessage(message)));
            return;
        }

        if (message.Type == MessageTypes.StockUpdated)
        {
            ApplyStockUpdate(message);
        }
        else if (message.Type == MessageTypes.Error)
        {
            ErrorReply error = message.GetData<ErrorReply>() ?? new ErrorReply(null, null);
            SetStatus($"Server báo lỗi {error.Code}: {error.Message ?? "không rõ nguyên nhân"}");
        }
    }

    // Cập nhật tồn của đúng productId từ STOCK_UPDATED rồi làm mới lưới và số lượng trong giỏ.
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

        string productIdText = update.ProductId.ValueKind switch
        {
            JsonValueKind.String => update.ProductId.GetString() ?? string.Empty,
            JsonValueKind.Number => update.ProductId.GetRawText(),
            _ => string.Empty
        };
        if (!int.TryParse(productIdText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int productId))
        {
            SetStatus($"Mã sản phẩm trong STOCK_UPDATED không hợp lệ: {productIdText}");
            return;
        }

        int productIndex = _products.FindIndex(product => product.ProductId == productId);
        if (productIndex < 0)
        {
            SetStatus($"Nhận cập nhật tồn kho cho productId {productId}, nhưng ID này không có trong danh sách POS.");
            return;
        }

        Product current = _products[productIndex];
        int newQuantity = update.NewQty.Value;
        _products[productIndex] = current with { Stock = newQuantity };
        RefreshCart();
        SetStatus($"Đã cập nhật tồn kho {current.Name}: còn {newQuantity}.");
    }

    private async Task LogoutAsync()
    {
        //Gửi LOGOUT trên phiên đã xác thực rồi đóng form kể cả khi kết nối server đã lỗi.
        btnDangXuat.Enabled = false;
        try
        {
            if (_networkClient?.IsConnected == true)
                await _networkClient.SendOneWayAsync(MessageTypes.Logout);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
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
        //Hủy đăng ký push và giải phóng phiên mạng cùng tài nguyên in khi đóng POS.
        if (_networkClient is not null)
        {
            _networkClient.PushMessageReceived -= HandlePushMessage;
            _networkClient.Dispose();
        }
        _invoiceDocument.Dispose();
        base.OnFormClosed(e);
    }
}
