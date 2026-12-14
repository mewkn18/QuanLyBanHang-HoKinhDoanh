using System.Collections;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Media;
using QLBH.Ui;

namespace ClientPOS;

/// <summary>
/// Giao diện POS cảm ứng kiểu "lưới sản phẩm + giỏ hàng bên phải".
///  - Trái: ô tìm / quét mã vạch, dưới là lưới thẻ sản phẩm có ảnh. Chạm thẻ = thêm vào giỏ.
///    Máy quét mã vạch (gõ mã + Enter vào ô quét) cũng thêm thẳng vào giỏ.
///  - Phải: giỏ hàng, nút − / + / Xóa, tổng tiền và nút THANH TOÁN lớn.
///  - Ảnh sản phẩm: thư mục images cạnh file .exe, tên file = mã vạch (8934000001.jpg / .png).
///    Không có ảnh thì vẽ ô màu có chữ viết tắt.
///  - THANH TOÁN mở CheckoutDialog, rồi dùng lại CompleteSaleAsync() của Đức để gửi CREATE_ORDER và in hóa đơn.
/// Lưới thẻ được dựng lại từ bảng dataGridView1 (đã ẩn) mà code của Đức vẫn cập nhật
/// (tải sản phẩm, tìm kiếm, STOCK_UPDATED, thay đổi giỏ), nên không phải sửa logic có sẵn.
/// </summary>
public partial class POSForm
{
    private readonly FlowLayoutPanel _tiles = new() { AutoScroll = true, WrapContents = true, Tag = "no-theme" };
    private readonly Label _scanBanner = new() { Tag = "no-theme", AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label _emptyCart = new() { Tag = "no-theme", TextAlign = ContentAlignment.MiddleCenter };
    private readonly Button _btnMinus = new() { Text = "−" };
    private readonly Button _btnPlus = new() { Text = "+" };
    private readonly Dictionary<int, Panel> _tileById = new();
    private readonly Dictionary<int, Label> _tileStock = new();
    private readonly System.Windows.Forms.Timer _bannerTimer = new() { Interval = 4000 };
    private bool _tilesPending;

    // Lưới bố cục (pixel)
    private const int M = 20;          // lề ngoài
    private const int G = 16;          // khoảng cách giữa các khối
    private const int TopH = 64;       // thanh tiêu đề
    private const int RightW = 470;    // độ rộng cột giỏ hàng
    private const int SummaryH = 200;  // khối tổng tiền ở cuối cột phải
    private const int BtnH = 52;
    private const int TileW = 176, TileH = 232, ImgH = 132;

    private static readonly string ImageDir = Path.Combine(AppContext.BaseDirectory, "images");

    private void SetupTouchPos()
    {
        // ---------- Thanh tiêu đề (panel1) ----------
        panel1.BackColor = UiTheme.PrimaryDark;
        panel1.Tag = "no-theme";
        foreach (Control c in new Control[] { _statusLabel, label1, label2 })
        {
            c.Tag = "no-theme";
            c.BackColor = Color.Transparent;
        }
        _statusLabel.ForeColor = Color.FromArgb(209, 250, 229);
        _statusLabel.Font = new Font(UiTheme.FontFamily, 10F);
        _statusLabel.AutoEllipsis = true;
        label1.Text = "Thu ngân";
        label1.Font = new Font(UiTheme.FontFamily, 10F);
        label1.ForeColor = Color.FromArgb(209, 250, 229);
        label2.Font = new Font(UiTheme.FontFamily, 13F, FontStyle.Bold);
        label2.ForeColor = Color.White;
        StyleFlat(btnDangXuat, UiTheme.PrimaryDark, Color.White, 11F, border: Color.FromArgb(167, 243, 208));

        // Tên cửa hàng ở góc trái thanh tiêu đề
        var brand = new Label
        {
            Text = "QUẦY BÁN HÀNG", AutoSize = true, Tag = "no-theme", BackColor = Color.Transparent,
            ForeColor = Color.White, Font = new Font(UiTheme.FontFamily, 15F, FontStyle.Bold), Location = new Point(M, 17),
        };
        panel1.Controls.Add(brand);
        brand.Name = "brand";

        // ---------- Cột trái (panel2): ô tìm / quét + lưới thẻ ----------
        label3.Visible = false;
        btnThemVaoGio.Visible = false;
        // Bảng sản phẩm cũ vẫn để "hiện" (code của Đức đặt CurrentCell trên nó) nhưng thu nhỏ, nằm dưới lưới thẻ.
        dataGridView1.TabStop = false;
        txtTimSanPham.Font = new Font(UiTheme.FontFamily, 15F);
        txtTimSanPham.PlaceholderText = "Tìm tên sản phẩm hoặc quét mã vạch…";

        _scanBanner.Font = new Font(UiTheme.FontFamily, 12F, FontStyle.Bold);
        _scanBanner.Padding = new Padding(14, 0, 0, 0);
        _scanBanner.Visible = false;
        _bannerTimer.Tick += (_, _) => { _bannerTimer.Stop(); _scanBanner.Visible = false; ApplyLayout(); };

        _tiles.BackColor = UiTheme.Surface;
        _tiles.Padding = new Padding(0, 4, 0, 4);
        panel2.Controls.Add(_tiles);
        panel2.Controls.Add(_scanBanner);

        // Lưới thẻ dựng lại mỗi khi bảng sản phẩm (ẩn) của Đức thay đổi.
        dataGridView1.RowsAdded += (_, _) => QueueRenderTiles();
        dataGridView1.RowsRemoved += (_, _) => QueueRenderTiles();

        // ---------- Cột phải (panel3): giỏ hàng ----------
        panel3.BackColor = UiTheme.Card;
        panel3.Tag = "no-theme";
        panel3.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, panel3.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        label4.Text = "Giỏ hàng";
        label4.Font = new Font(UiTheme.FontFamily, 14F, FontStyle.Bold);
        label4.ForeColor = UiTheme.Text;
        label4.Tag = "no-theme";
        label4.AutoSize = true;

        StyleCartGrid(dataGridView2);
        colGioSanPham.FillWeight = 46;
        colGioSoLuong.FillWeight = 14;
        colGioGia.Visible = false;              // ẩn cột Giá cho gọn (đơn giá đã có trên thẻ sản phẩm)
        colGioTien.FillWeight = 26;
        colGioSoLuong.HeaderText = "SL";
        colGioSoLuong.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        colGioSoLuong.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        colGioTien.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        colGioTien.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        dataGridView2.RowsAdded += (_, _) => _emptyCart.Visible = false;
        dataGridView2.RowsRemoved += (_, _) => _emptyCart.Visible = dataGridView2.Rows.Count == 0;

        _emptyCart.Text = "Chưa có sản phẩm\nChạm vào thẻ hoặc quét mã để thêm";
        _emptyCart.Font = new Font(UiTheme.FontFamily, 11F);
        _emptyCart.ForeColor = UiTheme.MutedText;
        _emptyCart.BackColor = UiTheme.Card;
        panel3.Controls.Add(_emptyCart);
        _emptyCart.BringToFront();

        panel3.Controls.Add(_btnMinus);
        panel3.Controls.Add(_btnPlus);
        StyleFlat(btnXoaSanPham, UiTheme.Card, UiTheme.Danger, 11F, border: UiTheme.Border);
        btnXoaSanPham.Text = "Xóa món";
        StyleFlat(_btnMinus, UiTheme.Card, UiTheme.Text, 20F, border: UiTheme.Border);
        StyleFlat(_btnPlus, UiTheme.Card, UiTheme.Text, 20F, border: UiTheme.Border);
        _btnMinus.Click += (_, _) => ChangeSelectedQuantity(-1);
        _btnPlus.Click += (_, _) => ChangeSelectedQuantity(+1);

        // ---------- Khối tổng tiền (panel4), đặt ở cuối cột phải ----------
        foreach (Control c in new Control[] { cboPaymentMethod, label14, label15, txtCustomerId, label13, label12, txtKhachDua, label9, label10, label5, txtGhiChu })
        {
            Control ctl = c;
            ctl.Visible = false;
            // UpdatePaymentControls() có thể bật lại các ô cũ -> luôn ẩn.
            ctl.VisibleChanged += (_, _) => { if (ctl.Visible) ctl.Visible = false; };
        }
        panel4.BackColor = UiTheme.Card;
        panel4.Tag = "no-theme";
        panel4.Paint += (_, e) =>
        {
            ControlPaint.DrawBorder(e.Graphics, panel4.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
            using var pen = new Pen(UiTheme.Border);
            e.Graphics.DrawLine(pen, 20, 66, panel4.Width - 20, 66);
        };
        label6.Text = "Số món";
        label8.Text = "Cần thanh toán";
        foreach (Label l in new[] { label6, label8 })
        {
            l.Font = new Font(UiTheme.FontFamily, 11F);
            l.ForeColor = UiTheme.MutedText;
            l.Tag = "no-theme";
            l.AutoSize = true;
        }
        label7.Font = new Font(UiTheme.FontFamily, 12F, FontStyle.Bold);
        label7.ForeColor = UiTheme.Text;
        label7.Tag = "no-theme";
        label7.AutoSize = true;
        label11.Font = new Font(UiTheme.FontFamily, 24F, FontStyle.Bold);
        label11.ForeColor = UiTheme.Success;
        label11.Tag = "no-theme";
        label11.AutoSize = true;
        // Tổng tiền đổi độ dài -> căn phải lại.
        label11.TextChanged += (_, _) => ApplyLayout();
        label7.TextChanged += (_, _) => ApplyLayout();
        StyleFlat(btnThanhToan, UiTheme.Success, Color.White, 18F);
        btnThanhToan.FlatAppearance.MouseOverBackColor = UiTheme.SuccessDark;
        btnThanhToan.Text = "THANH TOÁN";
        StyleFlat(btnXoaGio, Color.FromArgb(254, 242, 242), UiTheme.Danger, 12F, border: Color.FromArgb(254, 202, 202));
        btnXoaGio.Text = "Xóa giỏ";

        // Phím tắt: F2 tìm sản phẩm, F4 / F9 thanh toán, Esc xóa ô tìm.
        KeyPreview = true;
        KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.F2) { e.Handled = true; txtTimSanPham.Focus(); txtTimSanPham.SelectAll(); }
            else if (e.KeyCode is Keys.F9 or Keys.F4) { e.Handled = true; await OpenCheckoutAsync(); }
            else if (e.KeyCode == Keys.Escape && txtTimSanPham.Focused) { e.Handled = true; txtTimSanPham.Clear(); }
        };
        txtTimSanPham.PlaceholderText = "Tìm tên sản phẩm hoặc quét mã vạch… (F2)";
        btnThanhToan.Text = "THANH TOÁN (F9)";

        // Máy POS cảm ứng: mở toàn màn hình, bố cục tự co giãn.
        MinimumSize = new Size(1000, 600);
        BackColor = UiTheme.Surface;
        Load += (_, _) => { WindowState = FormWindowState.Maximized; ApplyLayout(); };
        Resize += (_, _) => ApplyLayout();
        Shown += (_, _) => { ApplyLayout(); RenderTiles(); FocusScan(); };
        Activated += (_, _) => FocusScan();
    }

    // ---------- Kiểu dáng ----------

    private static void StyleFlat(Button b, Color back, Color fore, float size, Color? border = null)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.UseVisualStyleBackColor = false;
        b.BackColor = back;
        b.ForeColor = fore;
        b.Font = new Font(UiTheme.FontFamily, size, FontStyle.Bold);
        b.FlatAppearance.BorderSize = border.HasValue ? 1 : 0;
        if (border.HasValue) b.FlatAppearance.BorderColor = border.Value;
        b.FlatAppearance.MouseDownBackColor = UiTheme.PrimaryLight;
        b.Cursor = Cursors.Hand;
        b.TabStop = false;
        b.Tag = "no-theme";
    }

    private static void StyleCartGrid(DataGridView g)
    {
        UiTheme.Apply(g);
        g.Tag = "no-theme";
        g.RowHeadersVisible = false;
        g.BorderStyle = BorderStyle.None;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.Font = new Font(UiTheme.FontFamily, 12F);
        g.RowTemplate.Height = 50;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = 38;
        g.ColumnHeadersDefaultCellStyle.BackColor = UiTheme.Card;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = UiTheme.Card;
        g.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.MutedText;
        g.ColumnHeadersDefaultCellStyle.Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
        g.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
        g.AlternatingRowsDefaultCellStyle.BackColor = UiTheme.Card;
    }

    // ---------- Bố cục ----------

    private bool _inLayout;

    /// <summary>Đặt mọi khối theo lưới, tính từ kích thước cửa sổ hiện tại.</summary>
    private void ApplyLayout()
    {
        if (_inLayout || ClientSize.Width < 400 || WindowState == FormWindowState.Minimized) return;
        _inLayout = true;
        SuspendLayout();
        int W = ClientSize.Width, H = ClientSize.Height;

        // Thanh tiêu đề
        panel1.SetBounds(0, 0, W, TopH);
        btnDangXuat.SetBounds(W - M - 130, 12, 130, 40);
        _btnShift.SetBounds(btnDangXuat.Left - 12 - 120, 12, 120, 40);
        label2.Location = new Point(_btnShift.Left - 24 - label2.PreferredWidth, 19);
        label1.Location = new Point(label2.Left - 8 - label1.PreferredWidth, 23);
        Control? brandLbl = panel1.Controls["brand"];
        int sx = (brandLbl?.Right ?? M + 200) + 24;
        _statusLabel.Location = new Point(sx, 23);
        _statusLabel.Size = new Size(Math.Max(100, label1.Left - sx - 24), 22);

        int y0 = TopH + M;
        int h = H - TopH - 2 * M;
        int leftW = W - 2 * M - G - RightW;

        // Cột trái
        panel2.SetBounds(M, y0, leftW, h);
        txtTimSanPham.SetBounds(0, 0, leftW, txtTimSanPham.PreferredHeight + 6);
        int gy = txtTimSanPham.Bottom + 12;
        if (_scanBanner.Visible)
        {
            _scanBanner.SetBounds(0, gy, leftW, 44);
            gy += 44 + 10;
        }
        _tiles.SetBounds(0, gy, leftW, h - gy);
        dataGridView1.SetBounds(0, gy, 2, 2);
        dataGridView1.SendToBack();

        // Cột phải: giỏ hàng (trên) + khối tổng tiền (dưới)
        int rx = M + leftW + G;
        int cartH = h - SummaryH - G;
        panel3.SetBounds(rx, y0, RightW, cartH);
        label4.Location = new Point(18, 14);
        int gridTop = 52, gridBottom = cartH - BtnH - 16;
        dataGridView2.SetBounds(1, gridTop, RightW - 2, gridBottom - gridTop);
        _emptyCart.SetBounds(1, gridTop + 40, RightW - 2, Math.Max(60, gridBottom - gridTop - 40));
        int by = cartH - BtnH - 12;
        btnXoaSanPham.SetBounds(14, by, 150, BtnH);
        _btnPlus.SetBounds(RightW - 14 - 96, by, 96, BtnH);
        _btnMinus.SetBounds(RightW - 14 - 96 - 10 - 96, by, 96, BtnH);

        panel4.SetBounds(rx, y0 + cartH + G, RightW, SummaryH);
        label6.Location = new Point(20, 22);
        label7.Location = new Point(RightW - 20 - label7.PreferredWidth, 21);
        label8.Location = new Point(20, 86);
        label11.Location = new Point(RightW - 16 - label11.PreferredWidth, 76);
        btnXoaGio.SetBounds(16, SummaryH - 16 - 64, 130, 64);
        btnThanhToan.SetBounds(156, SummaryH - 16 - 64, RightW - 156 - 16, 64);

        ResumeLayout();
        _inLayout = false;
    }

    // ---------- Lưới thẻ sản phẩm ----------

    private void QueueRenderTiles()
    {
        if (_tilesPending || !IsHandleCreated) return;
        _tilesPending = true;
        BeginInvoke(new Action(() => { _tilesPending = false; RenderTiles(); }));
    }

    /// <summary>Dựng lưới thẻ từ các dòng của bảng sản phẩm ẩn (đã lọc theo ô tìm, số "còn" đã trừ hàng trong giỏ).</summary>
    private void RenderTiles()
    {
        var rows = dataGridView1.Rows.Cast<DataGridViewRow>()
            .Where(r => r.Tag is Product)
            .Select(r => (P: (Product)r.Tag!, Available: ReadAvailable(r)))
            .ToList();

        _tiles.SuspendLayout();
        var visible = new HashSet<int>();
        int index = 0;
        foreach (var (p, available) in rows)
        {
            if (!_tileById.TryGetValue(p.ProductId, out Panel? tile))
            {
                tile = CreateTile(p);
                _tileById[p.ProductId] = tile;
                _tiles.Controls.Add(tile);
            }
            UpdateTileStock(p.ProductId, available);
            tile.Visible = true;
            _tiles.Controls.SetChildIndex(tile, index++);
            visible.Add(p.ProductId);
        }
        foreach ((int id, Panel tile) in _tileById)
            if (!visible.Contains(id)) tile.Visible = false;
        _tiles.ResumeLayout();
    }

    /// <summary>Cột cuối của bảng sản phẩm là số "Còn" (tồn trừ hàng đã trong giỏ).</summary>
    private static int ReadAvailable(DataGridViewRow r)
    {
        object? v = r.Cells[r.Cells.Count - 1].Value;
        return int.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), out int n) ? n : 0;
    }

    private Panel CreateTile(Product p)
    {
        var tile = new Panel
        {
            Size = new Size(TileW, TileH), Margin = new Padding(0, 0, 14, 14), BackColor = UiTheme.Card,
            Cursor = Cursors.Hand, Tag = "no-theme",
        };
        bool pressed = false;
        tile.Paint += (_, e) =>
        {
            Color c = pressed ? UiTheme.Primary : UiTheme.Border;
            int w = pressed ? 2 : 1;
            ControlPaint.DrawBorder(e.Graphics, tile.ClientRectangle, c, w, ButtonBorderStyle.Solid, c, w,
                ButtonBorderStyle.Solid, c, w, ButtonBorderStyle.Solid, c, w, ButtonBorderStyle.Solid);
        };

        var pic = new PictureBox
        {
            Location = new Point(1, 1), Size = new Size(TileW - 2, ImgH), SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.FromArgb(248, 250, 252), Image = LoadProductImage(p), Tag = "no-theme",
        };
        var name = new Label
        {
            Text = p.Name, AutoSize = false, AutoEllipsis = true, Location = new Point(10, ImgH + 8), Size = new Size(TileW - 20, 44),
            Font = new Font(UiTheme.FontFamily, 10.5F, FontStyle.Bold), ForeColor = UiTheme.Text, Tag = "no-theme",
        };
        var price = new Label
        {
            Text = FormatMoney(p.Price), AutoSize = false, Location = new Point(10, ImgH + 56), Size = new Size(TileW - 20, 24),
            Font = new Font(UiTheme.FontFamily, 12F, FontStyle.Bold), ForeColor = UiTheme.Success, Tag = "no-theme",
        };
        var stock = new Label
        {
            AutoSize = false, Location = new Point(10, ImgH + 78), Size = new Size(TileW - 20, 18),
            Font = new Font(UiTheme.FontFamily, 9F), ForeColor = UiTheme.MutedText, Tag = "no-theme",
        };
        tile.Controls.AddRange(new Control[] { pic, name, price, stock });
        _tileStock[p.ProductId] = stock;

        foreach (Control c in new Control[] { tile, pic, name, price, stock })
        {
            c.Click += (_, _) => AddProductToCart(p.ProductId, fromScan: false);
            c.MouseDown += (_, _) => { pressed = true; tile.Invalidate(); };
            c.MouseUp += (_, _) => { pressed = false; tile.Invalidate(); };
        }
        return tile;
    }

    private void UpdateTileStock(int productId, int available)
    {
        if (!_tileStock.TryGetValue(productId, out Label? stock)) return;
        stock.Text = available > 0 ? $"Còn {available}" : "Hết hàng";
        stock.ForeColor = available > 0 ? (available <= 5 ? UiTheme.Warning : UiTheme.MutedText) : UiTheme.Danger;
    }

    /// <summary>Ảnh trong thư mục images (tên = mã vạch). Không có thì vẽ ô màu có chữ viết tắt.</summary>
    private static Image LoadProductImage(Product p)
    {
        string key = p.Barcode ?? p.ProductId.ToString(CultureInfo.InvariantCulture);
        foreach (string ext in new[] { ".jpg", ".jpeg", ".png", ".bmp" })
        {
            string path = Path.Combine(ImageDir, key + ext);
            if (!File.Exists(path)) continue;
            try
            {
                // Đọc vào bộ nhớ để không khóa file ảnh.
                using var ms = new MemoryStream(File.ReadAllBytes(path));
                using var img = Image.FromStream(ms);
                return new Bitmap(img);
            }
            catch
            {
                // Ảnh lỗi định dạng thì dùng ảnh vẽ sẵn.
            }
        }
        return PlaceholderImage(p.Name);
    }

    private static readonly Color[] Pastels =
    {
        Color.FromArgb(219, 234, 254), Color.FromArgb(220, 252, 231), Color.FromArgb(254, 243, 199),
        Color.FromArgb(252, 231, 243), Color.FromArgb(237, 233, 254), Color.FromArgb(204, 251, 241),
    };
    private static readonly Color[] PastelInk =
    {
        Color.FromArgb(30, 64, 175), Color.FromArgb(21, 128, 61), Color.FromArgb(180, 83, 9),
        Color.FromArgb(190, 24, 93), Color.FromArgb(91, 33, 182), Color.FromArgb(15, 118, 110),
    };

    private static Image PlaceholderImage(string name)
    {
        var bmp = new Bitmap(TileW - 2, ImgH);
        int k = (int)((uint)name.Aggregate(17, (h, ch) => unchecked(h * 31 + ch)) % (uint)Pastels.Length);
        string initials = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => char.IsLetter(w[0])).Take(2).Select(w => char.ToUpper(w[0], CultureInfo.CurrentCulture)));
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(Pastels[k]);
        using var font = new Font(UiTheme.FontFamily, 30F, FontStyle.Bold);
        using var brush = new SolidBrush(PastelInk[k]);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(initials, font, brush, new RectangleF(0, 0, bmp.Width, bmp.Height), fmt);
        return bmp;
    }

    // ---------- Thêm vào giỏ (chạm thẻ / quét mã) ----------

    private void FocusScan()
    {
        if (!txtTimSanPham.IsDisposed) txtTimSanPham.Focus();
    }

    /// <summary>Enter ở ô tìm/quét: mã vạch khớp -> thêm vào giỏ; gõ tên khớp đúng 1 món -> thêm; còn lại chỉ lọc lưới.</summary>
    private void HandleScanEnter()
    {
        string code = txtTimSanPham.Text.Trim();
        if (code.Length == 0) return;

        Product? p = _products.FirstOrDefault(x => !x.IsDiscontinued &&
                                                   string.Equals(x.Barcode, code, StringComparison.OrdinalIgnoreCase));
        if (p == null && int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            p = _products.FirstOrDefault(x => !x.IsDiscontinued && x.ProductId == id);
        if (p == null)
        {
            var byName = _products.Where(x => !x.IsDiscontinued &&
                                              x.Name.Contains(code, StringComparison.CurrentCultureIgnoreCase)).Take(2).ToList();
            if (byName.Count == 1) p = byName[0];
        }

        if (p == null)
        {
            bool anyMatch = _products.Any(x => !x.IsDiscontinued && x.Name.Contains(code, StringComparison.CurrentCultureIgnoreCase));
            if (!anyMatch)
            {
                ShowBanner($"Không tìm thấy mã \"{code}\"", UiTheme.Danger);
                SystemSounds.Beep.Play();
                txtTimSanPham.Clear();
            }
            return;   // nhiều món khớp tên: giữ chữ để lưới chỉ hiện các món đó
        }

        txtTimSanPham.Clear();
        AddProductToCart(p.ProductId, fromScan: true);
    }

    private void AddProductToCart(int productId, bool fromScan)
    {
        Product? p = _products.FirstOrDefault(x => x.ProductId == productId);
        if (p == null) return;
        int inCart = _cart.TryGetValue(p.ProductId, out int q) ? q : 0;
        if (p.IsDiscontinued || inCart >= p.Stock)
        {
            ShowBanner($"Hết hàng: {p.Name} (tồn {p.Stock})", UiTheme.Warning);
            SystemSounds.Beep.Play();
            return;
        }

        _cart[p.ProductId] = inCart + 1;
        RefreshCart();
        SelectCartRow(p.ProductId);
        ShowBanner($"Đã thêm: {p.Name}   ·   {FormatMoney(p.Price)}   ·   trong giỏ: {inCart + 1}", UiTheme.Success);
        if (fromScan) FocusScan();
    }

    private void ShowBanner(string text, Color color)
    {
        _scanBanner.Text = text;
        _scanBanner.ForeColor = color;
        _scanBanner.BackColor = Color.FromArgb(28, color.R, color.G, color.B);
        bool wasHidden = !_scanBanner.Visible;
        _scanBanner.Visible = true;
        if (wasHidden) ApplyLayout();
        _bannerTimer.Stop();
        _bannerTimer.Start();
    }

    private void ChangeSelectedQuantity(int delta)
    {
        if (dataGridView2.CurrentRow?.Tag is not Product p)
        {
            ShowBanner("Chạm vào một món trong giỏ rồi bấm − hoặc +", UiTheme.MutedText);
            return;
        }
        int qty = (_cart.TryGetValue(p.ProductId, out int q) ? q : 0) + delta;
        if (qty > p.Stock)
        {
            ShowBanner($"Hết hàng: {p.Name} (tồn {p.Stock})", UiTheme.Warning);
            return;
        }
        if (qty <= 0) _cart.Remove(p.ProductId);
        else _cart[p.ProductId] = qty;
        RefreshCart();
        SelectCartRow(p.ProductId);
    }

    private void SelectCartRow(int productId)
    {
        foreach (DataGridViewRow row in dataGridView2.Rows)
        {
            if (row.Tag is Product p && p.ProductId == productId)
            {
                dataGridView2.CurrentCell = row.Cells[colGioSanPham.Index];
                return;
            }
        }
    }

    // ---------- Thanh toán ----------

    /// <summary>Bấm THANH TOÁN: mở màn hình thanh toán cảm ứng, rồi gửi đơn bằng hàm có sẵn.</summary>
    private async Task OpenCheckoutAsync()
    {
        if (_cart.Count == 0)
        {
            ShowBanner("Giỏ hàng đang trống", UiTheme.Warning);
            return;
        }

        using var dlg = new CheckoutDialog(GetCartTotal(), FindCustomerByPhoneAsync, AddCustomerAsync);
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            FocusScan();
            return;
        }

        // Đổ kết quả vào các ô cũ (đang ẩn) để CompleteSaleAsync() xử lý như trước.
        PaymentMethodChoice? choice = (cboPaymentMethod.DataSource as IEnumerable)?
            .Cast<PaymentMethodChoice>().FirstOrDefault(c => c.Method == dlg.Method);
        if (choice != null) cboPaymentMethod.SelectedItem = choice;
        txtKhachDua.Text = dlg.Paid.ToString("0", CultureInfo.InvariantCulture);
        txtCustomerId.Text = dlg.CustomerId?.ToString(CultureInfo.InvariantCulture) ?? "";
        _lastCustomerName = dlg.CustomerName;     // in lên hóa đơn 80mm
        _lastCustomerPhone = dlg.CustomerPhone;

        await CompleteSaleAsync();
        FocusScan();
    }
}
