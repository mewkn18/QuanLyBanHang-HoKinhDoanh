using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common;
using QLBH.Ui;
using Message = Common.Message;

namespace ClientManager;

/// <summary>
/// Khung chính của Chủ hộ (kiểu trang quản trị):
///  - Menu bên trái màu tối, chia nhóm; mục đang mở tô xanh.
///  - Thanh tiêu đề xanh: nút thu gọn menu, trạng thái kết nối, tên người dùng, Đăng xuất.
///  - Vùng nội dung: các màn hình Sản phẩm, Kho, Báo cáo, Nhân viên, Công nợ được NHÚNG vào khung
///    (Form.TopLevel = false) thay vì mở cửa sổ rời. Mỗi màn hình tạo một lần và giữ lại khi chuyển trang.
///  - Trang chủ (DashboardPage): 4 thẻ số liệu + biểu đồ doanh thu tuần + hoạt động trực tiếp.
/// Chỉ dùng các message có sẵn: GET_REPORT, GET_PRODUCTS, GET_CUSTOMERS, NEW_ORDER_NOTIFY, STOCK_UPDATED, LOGOUT.
/// </summary>
public class MainForm : Form
{
    public static readonly Color Sidebar = Color.FromArgb(37, 42, 55);
    public static readonly Color SidebarHover = Color.FromArgb(51, 57, 74);
    public static readonly Color SidebarText = Color.FromArgb(203, 213, 225);
    public static readonly Color SidebarMuted = Color.FromArgb(120, 130, 150);

    private readonly Panel _sidebar = new() { Dock = DockStyle.Left, Width = 256, BackColor = Sidebar, Tag = "no-theme" };
    private readonly Panel _header = new() { Dock = DockStyle.Top, Height = 64, BackColor = UiTheme.Primary, Tag = "no-theme" };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Padding = new Padding(24), Tag = "no-theme" };
    private readonly Label _pageTitle = new() { AutoSize = true, Tag = "no-theme" };
    private readonly Label _lblConn = new() { AutoSize = true, Tag = "no-theme" };
    private readonly System.Windows.Forms.Timer _connTimer = new() { Interval = 2000 };

    private readonly Dictionary<string, Control> _pages = new();
    private string _currentKey = "";

    public MainForm()
    {
        Text = "Quản lý bán hàng - Chủ hộ";
        ClientSize = new Size(1366, 800);
        MinimumSize = new Size(1000, 600);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        BackColor = UiTheme.Surface;
        Font = new Font(UiTheme.FontFamily, 10F);
        KeyPreview = true;

        BuildSidebar();
        BuildHeader();
        Controls.Add(_content);   // Fill: thêm trước để nằm sau header/sidebar khi dock
        Controls.Add(_header);
        Controls.Add(_sidebar);

        _connTimer.Tick += (_, _) => UpdateConnection();
        Shown += (_, _) =>
        {
            UpdateConnection();
            _connTimer.Start();
            Navigate("home");
        };
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _connTimer.Stop();
        _connTimer.Dispose();
        foreach (Control c in _pages.Values)
            if (c is Form f && !f.IsDisposed) f.Close();
        base.OnFormClosed(e);
    }

    public static string DisplayName() =>
        string.IsNullOrWhiteSpace(AppSession.FullName) ? AppSession.Username : AppSession.FullName;

    // ---------------- Menu trái ----------------

    private readonly List<NavItem> _nav = new();

    private void BuildSidebar()
    {
        var logo = new Panel { Dock = DockStyle.Top, Height = 80, BackColor = Sidebar, Tag = "no-theme" };
        logo.Paint += (_, e) =>
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = NavItem.Round(new RectangleF(22, 19, 42, 42), 10))
            using (var b = new LinearGradientBrush(new Rectangle(22, 19, 42, 42), UiTheme.Primary, Color.FromArgb(52, 211, 153), 45f))
                g.FillPath(b, path);
            using (var pen = new Pen(Color.White, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                Icons.Draw(g, "shop", new RectangleF(31, 28, 24, 24), pen);
            using var fName = new Font(UiTheme.FontFamily, 12.5F, FontStyle.Bold);
            using var fSub = new Font(UiTheme.FontFamily, 8.5F);
            using var white = new SolidBrush(Color.White);
            using var muted = new SolidBrush(SidebarMuted);
            g.DrawString("Hộ Kinh Doanh", fName, white, 74, 19);
            g.DrawString("Quản lý bán hàng", fSub, muted, 76, 43);
            using var line = new Pen(Color.FromArgb(55, 62, 80));
            g.DrawLine(line, 18, logo.Height - 1, logo.Width - 18, logo.Height - 1);
        };

        var list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            BackColor = Sidebar, Padding = new Padding(12, 10, 0, 12), Tag = "no-theme",
        };

        void Section(string title) => list.Controls.Add(new Label
        {
            Text = title, AutoSize = false, Size = new Size(222, 32), TextAlign = ContentAlignment.BottomLeft, UseMnemonic = false,
            Padding = new Padding(12, 0, 0, 5), ForeColor = SidebarMuted, Tag = "no-theme",
            Font = new Font(UiTheme.FontFamily, 8F, FontStyle.Bold),
        });
        void Item(string key, string icon, string text)
        {
            var n = new NavItem(key, icon, text);
            n.Click += (_, _) => Navigate(key);
            _nav.Add(n);
            list.Controls.Add(n);
        }

        Item("home", "home", "Trang chủ");
        Section("BÁN HÀNG");
        Item("orders", "receipt", "Đơn bán hàng");
        Section("HÀNG HÓA & KHO");
        Item("products", "box", "Sản phẩm");
        Item("inventory", "import", "Nhập hàng / Tồn kho");
        Item("imports", "clipboard", "Lịch sử nhập hàng");
        Section("KHÁCH HÀNG");
        Item("debts", "wallet", "Khách hàng & Công nợ");
        Section("BÁO CÁO");
        Item("report", "chart", "Báo cáo doanh thu");
        Item("shifts", "clock", "Lịch sử kết ca");
        Section("HỆ THỐNG");
        Item("staff", "users", "Nhân viên");
        Item("sessions", "monitor", "Máy đang kết nối");
        Item("loginlog", "shield", "Nhật ký đăng nhập");

        _sidebar.Controls.Add(list);
        _sidebar.Controls.Add(logo);
    }

    private void HighlightMenu()
    {
        foreach (NavItem n in _nav) n.Selected = n.Key == _currentKey;
    }

    // ---------------- Thanh tiêu đề ----------------

    private void BuildHeader()
    {
        var burger = new Panel { Size = new Size(48, 64), Location = new Point(8, 0), Cursor = Cursors.Hand, BackColor = Color.Transparent, Tag = "no-theme" };
        burger.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.White, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            foreach (int y in new[] { 24, 32, 40 }) e.Graphics.DrawLine(pen, 14, y, 34, y);
        };
        burger.Click += (_, _) => _sidebar.Width = _sidebar.Width > 0 ? 0 : 256;

        _pageTitle.Location = new Point(60, 18);
        _pageTitle.UseMnemonic = false;
        _pageTitle.ForeColor = Color.White;
        _pageTitle.Font = new Font(UiTheme.FontFamily, 14F, FontStyle.Bold);

        _lblConn.Font = new Font(UiTheme.FontFamily, 9.5F, FontStyle.Bold);
        _lblConn.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        var user = new Label
        {
            Text = DisplayName(), AutoSize = true, Tag = "no-theme", Anchor = AnchorStyles.Top | AnchorStyles.Right,
            ForeColor = Color.White, Font = new Font(UiTheme.FontFamily, 10.5F, FontStyle.Bold),
        };
        var role = new Label
        {
            Text = "Chủ hộ", AutoSize = true, Tag = "no-theme", Anchor = AnchorStyles.Top | AnchorStyles.Right,
            ForeColor = Color.FromArgb(209, 250, 229), Font = new Font(UiTheme.FontFamily, 8.5F),
        };
        var avatar = new Label
        {
            Text = Initials(DisplayName()), AutoSize = false, Size = new Size(40, 40), Tag = "no-theme",
            TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.White, ForeColor = UiTheme.Primary,
            Font = new Font(UiTheme.FontFamily, 11F, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        var logout = new Button
        {
            Text = "Đăng xuất", FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, BackColor = UiTheme.Primary,
            ForeColor = Color.White, Font = new Font(UiTheme.FontFamily, 9.5F, FontStyle.Bold), Cursor = Cursors.Hand,
            Size = new Size(104, 36), Tag = "no-theme", Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        logout.FlatAppearance.BorderColor = Color.FromArgb(167, 243, 208);
        logout.FlatAppearance.MouseOverBackColor = UiTheme.PrimaryDark;
        logout.Click += async (_, _) => await LogoutAsync();

        _header.Controls.AddRange(new Control[] { burger, _pageTitle, _lblConn, user, role, avatar, logout });
        _header.Layout += (_, _) =>
        {
            int r = _header.Width - 20;
            logout.Location = new Point(r - logout.Width, 14); r = logout.Left - 18;
            avatar.Location = new Point(r - avatar.Width, 12); r = avatar.Left - 10;
            user.Location = new Point(r - user.PreferredWidth, 13);
            role.Location = new Point(r - role.PreferredWidth, 35);
            r = Math.Min(user.Left, role.Left) - 28;
            _lblConn.Location = new Point(r - _lblConn.PreferredWidth, 23);
        };
    }

    private static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "?" : parts.Length == 1
            ? parts[0][..1].ToUpperInvariant()
            : (parts[^2][..1] + parts[^1][..1]).ToUpperInvariant();
    }

    private void UpdateConnection()
    {
        bool ok = AppSession.Client.IsConnected;
        _lblConn.Text = ok ? $"● Đã kết nối {AppSession.Host}:{AppSession.Port}" : "● Mất kết nối, đang thử lại…";
        _lblConn.ForeColor = ok ? Color.FromArgb(209, 250, 229) : Color.FromArgb(254, 202, 202);
        _header.PerformLayout();
    }

    private async Task LogoutAsync()
    {
        if (MessageBox.Show(this, "Đăng xuất khỏi hệ thống?", "Đăng xuất", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        // Server không trả lời LOGOUT -> không chờ phản hồi, chỉ gửi rồi đóng.
        _ = AppSession.Client.SendRequestAsync(MessageTypes.Logout).ContinueWith(_ => { });
        await Task.Delay(300);
        Close();
    }

    // ---------------- Điều hướng ----------------

    private void Navigate(string key)
    {
        if (!_pages.TryGetValue(key, out Control? page) || page.IsDisposed)
        {
            page = key switch
            {
                "home" => new DashboardPage(),
                "products" => Embed(new FrmProducts()),
                "inventory" => Embed(new FrmInventory()),
                "debts" => Embed(new FrmDebts()),
                "staff" => Embed(new FrmStaff()),
                "report" => Embed(new FrmReport()),
                "orders" => new OrdersPage(),
                "imports" => new ImportsPage(),
                "sessions" => new SessionsPage(),
                "loginlog" => new LoginLogPage(),
                "shifts" => new ShiftsPage(),
                _ => new DashboardPage(),
            };
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            _pages[key] = page;
            _content.Controls.Add(page);
            if (page is Form f) f.Show();
        }

        foreach (Control c in _pages.Values) if (c != page) c.Visible = false;
        page.Visible = true;
        page.BringToFront();
        _currentKey = key;
        _pageTitle.Text = key switch
        {
            "products" => "Sản phẩm",
            "inventory" => "Nhập hàng / Tồn kho",
            "orders" => "Đơn bán hàng",
            "imports" => "Lịch sử nhập hàng",
            "sessions" => "Máy đang kết nối",
            "loginlog" => "Nhật ký đăng nhập",
            "shifts" => "Lịch sử kết ca",
            "debts" => "Khách hàng & Công nợ",
            "staff" => "Nhân viên",
            "report" => "Báo cáo doanh thu",
            _ => "Trang chủ",
        };
        HighlightMenu();
        if (page is DashboardPage d) _ = d.RefreshAsync();
    }

    /// <summary>Nhúng một Form vào vùng nội dung (bỏ viền, không phải cửa sổ rời).</summary>
    private static Form Embed(Form f)
    {
        f.TopLevel = false;
        f.FormBorderStyle = FormBorderStyle.None;
        f.ShowInTaskbar = false;
        f.BackColor = UiTheme.Surface;
        UiTheme.Apply(f);
        return f;
    }
}

/// <summary>
/// Trang chủ: lời chào, 4 thẻ số liệu, biểu đồ doanh thu tuần (Thứ 2 → Chủ nhật), hoạt động trực tiếp.
/// Tự tải lại khi server đẩy NEW_ORDER_NOTIFY / STOCK_UPDATED.
/// </summary>
public sealed class DashboardPage : UserControl
{
    private sealed record DayDto(string Date, int Invoices, decimal Revenue);
    private sealed record ReportDto(int InvoiceCount, decimal Revenue, List<DayDto>? ByDay);
    private sealed record ItemsDto(List<System.Text.Json.JsonElement>? Items);
    private sealed record ProductListDto(List<ProductDto>? Items);
    private sealed record ProductDto(int ProductId, string Name, int Stock, int MinStock);
    private sealed record NewOrderDto(int OrderId, decimal Total, string? PaymentMethod, string? Cashier);

    private readonly Label _kRevenue = new(), _kProducts = new(), _kOrders = new(), _kCustomers = new();
    private readonly Label _kProductsNote = new();
    private readonly Label _chartTotal = new() { Tag = "no-theme", AutoSize = true };
    private readonly RevenueChart _chart = new();
    private readonly ListView _feed = new();
    private bool _busy, _again;

    public DashboardPage()
    {
        BackColor = UiTheme.Surface;
        Font = new Font(UiTheme.FontFamily, 10F);
        Tag = "no-theme";

        // Lời chào
        var top = new Panel { Dock = DockStyle.Top, Height = 64, Tag = "no-theme" };
        top.Controls.Add(new Label
        {
            Text = $"Xin chào: {MainForm.DisplayName()}", AutoSize = true, Location = new Point(2, 6), Tag = "no-theme",
            ForeColor = UiTheme.Text, Font = new Font(UiTheme.FontFamily, 16F, FontStyle.Bold),
        });
        top.Controls.Add(new Label
        {
            Text = DateTime.Today.ToString("dddd, 'ngày' dd/MM/yyyy", CultureInfo.GetCultureInfo("vi-VN")),
            AutoSize = true, Location = new Point(4, 38), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 9.5F),
        });

        // 4 thẻ số liệu
        var kpis = new TableLayoutPanel { Dock = DockStyle.Top, Height = 150, ColumnCount = 4, Padding = new Padding(0, 0, 0, 18), Tag = "no-theme" };
        for (int i = 0; i < 4; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        kpis.Controls.Add(Kpi("Doanh thu", "Tuần này", _kRevenue, null, UiTheme.Primary, "chart"), 0, 0);
        kpis.Controls.Add(Kpi("Tổng sản phẩm", "Đang bán", _kProducts, _kProductsNote, Color.FromArgb(37, 99, 235), "box"), 1, 0);
        kpis.Controls.Add(Kpi("Tổng đơn", "Tuần này", _kOrders, null, UiTheme.Danger, "receipt"), 2, 0);
        kpis.Controls.Add(Kpi("Khách hàng", "Tất cả", _kCustomers, null, Color.FromArgb(124, 58, 237), "users"), 3, 0);

        // Biểu đồ + hoạt động
        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Tag = "no-theme" };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var chartCard = Card(new Padding(0, 0, 9, 0));
        chartCard.Padding = new Padding(20, 74, 20, 16);
        chartCard.Controls.Add(_chart);
        _chart.Dock = DockStyle.Fill;
        chartCard.Controls.Add(new Label
        {
            Text = "Doanh thu tuần này", AutoSize = true, Location = new Point(20, 16), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 11F),
        });
        _chartTotal.Location = new Point(20, 38);
        _chartTotal.ForeColor = UiTheme.Text;
        _chartTotal.Font = new Font(UiTheme.FontFamily, 15F, FontStyle.Bold);
        chartCard.Controls.Add(_chartTotal);

        var feedCard = Card(new Padding(9, 0, 0, 0));
        feedCard.Padding = new Padding(16, 50, 16, 12);
        feedCard.Controls.Add(_feed);
        feedCard.Controls.Add(new Label
        {
            Text = "● Hoạt động trực tiếp", AutoSize = true, Location = new Point(16, 16), Tag = "no-theme",
            ForeColor = UiTheme.Primary, Font = new Font(UiTheme.FontFamily, 11F, FontStyle.Bold),
        });
        _feed.Dock = DockStyle.Fill;
        _feed.View = View.Details;
        _feed.FullRowSelect = true;
        _feed.HeaderStyle = ColumnHeaderStyle.None;
        _feed.BorderStyle = BorderStyle.None;
        _feed.Font = new Font(UiTheme.FontFamily, 9.5F);
        _feed.Columns.Add("Giờ", 70);
        _feed.Columns.Add("Nội dung", 400);

        bottom.Controls.Add(chartCard, 0, 0);
        bottom.Controls.Add(feedCard, 1, 0);

        Controls.Add(bottom);
        Controls.Add(kpis);
        Controls.Add(top);

        AppSession.Client.PushMessageReceived += OnPush;
        Disposed += (_, _) => AppSession.Client.PushMessageReceived -= OnPush;
        AddFeed($"{MainForm.DisplayName()} đăng nhập", UiTheme.Primary);
    }

    private static Panel Card(Padding margin)
    {
        var p = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Card, Margin = margin, Tag = "no-theme" };
        p.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, p.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        return p;
    }

    private static Control Kpi(string title, string caption, Label value, Label? note, Color accent, string icon)
    {
        var card = Card(new Padding(0, 0, 16, 0));
        var ic = new Panel { Size = new Size(42, 42), Location = new Point(18, 16), BackColor = UiTheme.Card, Tag = "no-theme" };
        ic.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = NavItem.Round(new RectangleF(0, 0, 41, 41), 10))
            using (var bg = new SolidBrush(Color.FromArgb(28, accent)))
                e.Graphics.FillPath(bg, path);
            using var pen = new Pen(accent, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            Icons.Draw(e.Graphics, icon, new RectangleF(10, 10, 22, 22), pen);
        };
        var t = new Label
        {
            Text = title, AutoSize = true, Location = new Point(68, 27), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 11F),
        };
        value.Text = "…";
        value.AutoSize = true;
        value.Location = new Point(16, 64);
        value.ForeColor = accent;
        value.Font = new Font(UiTheme.FontFamily, 21F, FontStyle.Bold);
        value.Tag = "no-theme";
        var c = new Label
        {
            Text = caption, AutoSize = true, Location = new Point(19, 104), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 9F),
        };
        card.Controls.AddRange(new Control[] { ic, t, value, c });
        if (note != null)
        {
            note.AutoSize = true;
            note.Location = new Point(90, 104);
            note.Font = new Font(UiTheme.FontFamily, 9F, FontStyle.Bold);
            note.ForeColor = UiTheme.Warning;
            note.Tag = "no-theme";
            card.Controls.Add(note);
        }
        return card;
    }

    public async Task RefreshAsync()
    {
        if (_busy) { _again = true; return; }
        _busy = true;
        try
        {
            do
            {
                _again = false;
                DateTime today = DateTime.Today;
                int offset = ((int)today.DayOfWeek + 6) % 7;      // Thứ 2 = 0
                DateTime monday = today.AddDays(-offset);
                DateTime sunday = monday.AddDays(6);

                Message rep = await AppSession.Client.SendRequestAsync(MessageTypes.GetReport,
                    new { from = monday.ToString("yyyy-MM-dd"), to = sunday.ToString("yyyy-MM-dd"), topN = 1 });
                if (rep.Type != MessageTypes.Error && rep.GetData<ReportDto>() is { } r)
                {
                    _kRevenue.Text = Money(r.Revenue);
                    _kOrders.Text = r.InvoiceCount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
                    _chartTotal.Text = $"{Money(r.Revenue)} đ";
                    var values = new decimal[7];
                    foreach (var d in r.ByDay ?? new List<DayDto>())
                        if (DateTime.TryParse(d.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                        {
                            int idx = (dt.Date - monday).Days;
                            if (idx is >= 0 and < 7) values[idx] = d.Revenue;
                        }
                    _chart.SetData(values, offset);
                }

                Message prods = await AppSession.Client.SendRequestAsync(MessageTypes.GetProducts, new { });
                if (prods.Type != MessageTypes.Error)
                {
                    var items = prods.GetData<ProductListDto>()?.Items ?? new List<ProductDto>();
                    _kProducts.Text = items.Count.ToString();
                    int low = items.Count(p => p.Stock <= p.MinStock);
                    _kProductsNote.Text = low > 0 ? $"· {low} sắp hết" : "";
                }

                Message cus = await AppSession.Client.SendRequestAsync(MessageTypes.GetCustomers, new { });
                if (cus.Type != MessageTypes.Error)
                    _kCustomers.Text = (cus.GetData<ItemsDto>()?.Items?.Count ?? 0).ToString();
            } while (_again);
        }
        catch (Exception ex)
        {
            AddFeed("Không tải được số liệu: " + ex.Message, UiTheme.Danger);
        }
        finally
        {
            _busy = false;
        }
    }

    private void OnPush(Message msg)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(new Action(async () =>
        {
            if (msg.Type == MessageTypes.NewOrderNotify)
            {
                var o = msg.GetData<NewOrderDto>();
                string method = o?.PaymentMethod switch { "TRANSFER" => "chuyển khoản", "DEBT" => "ghi nợ", _ => "tiền mặt" };
                string text = o == null ? "Có đơn hàng mới" :
                    $"Đơn #{o.OrderId} · {Money(o.Total)} đ · {method}" + (string.IsNullOrEmpty(o.Cashier) ? "" : $" · {o.Cashier}");
                AddFeed(text, UiTheme.Primary);
                UiTheme.ShowToast("Có đơn hàng mới", text, UiTheme.Primary);
                await RefreshAsync();
            }
            else if (msg.Type == MessageTypes.StockUpdated)
            {
                await RefreshAsync();
            }
        }));
    }

    private void AddFeed(string text, Color color)
    {
        var item = new ListViewItem(new[] { DateTime.Now.ToString("HH:mm:ss"), text }) { ForeColor = UiTheme.Text, UseItemStyleForSubItems = false };
        item.SubItems[0].ForeColor = color;
        _feed.Items.Insert(0, item);
        while (_feed.Items.Count > 100) _feed.Items.RemoveAt(_feed.Items.Count - 1);
    }

    private static string Money(decimal v) => v.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
}

/// <summary>Biểu đồ vùng (area chart) doanh thu 7 ngày, vẽ bằng GDI+.</summary>
public sealed class RevenueChart : Control
{
    private decimal[] _values = new decimal[7];
    private int _todayIndex = -1;
    private static readonly string[] Days = { "Thứ 2", "Thứ 3", "Thứ 4", "Thứ 5", "Thứ 6", "Thứ 7", "CN" };

    public RevenueChart()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = UiTheme.Card;
        Font = new Font(UiTheme.FontFamily, 8.5F);
        Tag = "no-theme";
    }

    public void SetData(decimal[] values, int todayIndex)
    {
        _values = values;
        _todayIndex = todayIndex;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var vi = CultureInfo.GetCultureInfo("vi-VN");

        decimal max = Math.Max(_values.Max(), 1);
        decimal step = NiceStep(max / 4);
        decimal top = step * 4;

        int left = 92, right = 12, topPad = 8, bottom = 28;
        var plot = new Rectangle(left, topPad, Math.Max(10, Width - left - right), Math.Max(10, Height - topPad - bottom));

        using var gridPen = new Pen(UiTheme.Border);
        using var textBrush = new SolidBrush(UiTheme.MutedText);
        var rightFmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        var centerFmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };

        for (int i = 0; i <= 4; i++)
        {
            float y = plot.Bottom - plot.Height * i / 4f;
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            g.DrawString((step * i).ToString("N0", vi) + " đ", Font, textBrush, new RectangleF(0, y - 10, left - 8, 20), rightFmt);
        }

        var pts = new PointF[7];
        for (int i = 0; i < 7; i++)
        {
            float x = plot.Left + plot.Width * i / 6f;
            float y = plot.Bottom - (float)(_values[i] / top) * plot.Height;
            pts[i] = new PointF(x, y);
            g.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);
            using var dayBrush = new SolidBrush(i == _todayIndex ? UiTheme.Primary : UiTheme.MutedText);
            using var dayFont = new Font(Font, i == _todayIndex ? FontStyle.Bold : FontStyle.Regular);
            g.DrawString(Days[i], dayFont, dayBrush, new RectangleF(x - 40, plot.Bottom + 6, 80, 20), centerFmt);
        }

        // Chỉ vẽ tới hôm nay (các ngày sau chưa có số liệu), nối bằng đường thẳng để không vẽ lõm dưới 0.
        int last = _todayIndex is >= 0 and < 7 ? _todayIndex : 6;
        var shown = pts.Take(last + 1).ToArray();
        if (shown.Length >= 2)
        {
            using (var path = new GraphicsPath())
            {
                path.AddLines(shown);
                path.AddLine(shown[^1].X, shown[^1].Y, shown[^1].X, plot.Bottom);
                path.AddLine(shown[^1].X, plot.Bottom, shown[0].X, plot.Bottom);
                path.CloseFigure();
                using var fill = new LinearGradientBrush(plot, Color.FromArgb(110, UiTheme.Primary), Color.FromArgb(10, UiTheme.Primary), LinearGradientMode.Vertical);
                g.FillPath(fill, path);
            }
            using var linePen = new Pen(UiTheme.Primary, 2.5f);
            g.DrawLines(linePen, shown);
        }
        using var dot = new SolidBrush(UiTheme.Primary);
        using var ring = new SolidBrush(UiTheme.Card);
        foreach (PointF p in shown)
        {
            g.FillEllipse(dot, p.X - 5, p.Y - 5, 10, 10);
            g.FillEllipse(ring, p.X - 2, p.Y - 2, 4, 4);
        }
    }

    private static decimal NiceStep(decimal raw)
    {
        if (raw <= 0) return 1;
        double r = (double)raw;
        double mag = Math.Pow(10, Math.Floor(Math.Log10(r)));
        double n = r / mag;
        double nice = n <= 1 ? 1 : n <= 2 ? 2 : n <= 2.5 ? 2.5 : n <= 5 ? 5 : 10;
        return (decimal)(nice * mag);
    }
}

/// <summary>Một mục menu trái: tự vẽ nền bo góc, vạch chọn, biểu tượng nét mảnh và chữ.</summary>
public sealed class NavItem : Control
{
    public string Key { get; }
    private readonly string _icon;
    private bool _hover, _selected;

    public NavItem(string key, string icon, string text)
    {
        Key = key;
        _icon = icon;
        Text = text;
        Size = new Size(232, 44);
        Margin = new Padding(0, 2, 0, 2);
        Cursor = Cursors.Hand;
        Font = new Font(UiTheme.FontFamily, 10.5F, FontStyle.Bold);
        Tag = "no-theme";
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                 | ControlStyles.ResizeRedraw, true);
        BackColor = MainForm.Sidebar;
    }

    public bool Selected
    {
        get => _selected;
        set { _selected = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    public static System.Drawing.Drawing2D.GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new System.Drawing.Drawing2D.GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(MainForm.Sidebar);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var box = new RectangleF(0, 1, Width - 12, Height - 2);
        if (_selected || _hover)
        {
            using var path = Round(box, 9);
            using var b = new SolidBrush(_selected ? UiTheme.Primary : MainForm.SidebarHover);
            g.FillPath(b, path);
        }
        Color fg = _selected ? Color.White : (_hover ? Color.White : MainForm.SidebarText);
        using (var pen = new Pen(fg, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            Icons.Draw(g, _icon, new RectangleF(16, (Height - 20) / 2f, 20, 20), pen);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(48, 0, Width - 60, Height), fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Bộ biểu tượng nét mảnh vẽ bằng GDI+ (không cần file ảnh, không phụ thuộc font emoji).</summary>
public static class Icons
{
    public static void Draw(Graphics g, string name, RectangleF r, Pen pen)
    {
        float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        PointF P(float fx, float fy) => new(x + w * fx, y + h * fy);
        void L(float x1, float y1, float x2, float y2) => g.DrawLine(pen, P(x1, y1), P(x2, y2));
        void Rr(float x1, float y1, float x2, float y2, float rad)
        {
            using var path = NavItem.Round(new RectangleF(x + w * x1, y + h * y1, w * (x2 - x1), h * (y2 - y1)), rad);
            g.DrawPath(pen, path);
        }

        switch (name)
        {
            case "clock":
                g.DrawEllipse(pen, x + w * 0.08f, y + h * 0.08f, w * 0.84f, h * 0.84f);
                g.DrawLines(pen, new[] { P(0.5f, 0.26f), P(0.5f, 0.5f), P(0.68f, 0.62f) });
                break;
            case "home":
                g.DrawLines(pen, new[] { P(0.08f, 0.48f), P(0.5f, 0.1f), P(0.92f, 0.48f) });
                g.DrawLines(pen, new[] { P(0.2f, 0.38f), P(0.2f, 0.9f), P(0.8f, 0.9f), P(0.8f, 0.38f) });
                g.DrawLines(pen, new[] { P(0.42f, 0.9f), P(0.42f, 0.64f), P(0.58f, 0.64f), P(0.58f, 0.9f) });
                break;
            case "receipt":
                g.DrawLines(pen, new[] { P(0.2f, 0.08f), P(0.2f, 0.92f), P(0.35f, 0.82f), P(0.5f, 0.92f), P(0.65f, 0.82f), P(0.8f, 0.92f), P(0.8f, 0.08f), P(0.2f, 0.08f) });
                L(0.34f, 0.3f, 0.66f, 0.3f); L(0.34f, 0.47f, 0.66f, 0.47f); L(0.34f, 0.64f, 0.54f, 0.64f);
                break;
            case "box":
                g.DrawPolygon(pen, new[] { P(0.5f, 0.06f), P(0.92f, 0.27f), P(0.92f, 0.73f), P(0.5f, 0.94f), P(0.08f, 0.73f), P(0.08f, 0.27f) });
                g.DrawLines(pen, new[] { P(0.08f, 0.27f), P(0.5f, 0.48f), P(0.92f, 0.27f) });
                L(0.5f, 0.48f, 0.5f, 0.94f);
                break;
            case "import":
                L(0.5f, 0.06f, 0.5f, 0.6f);
                g.DrawLines(pen, new[] { P(0.3f, 0.42f), P(0.5f, 0.62f), P(0.7f, 0.42f) });
                g.DrawLines(pen, new[] { P(0.08f, 0.6f), P(0.08f, 0.9f), P(0.92f, 0.9f), P(0.92f, 0.6f) });
                break;
            case "clipboard":
                Rr(0.16f, 0.14f, 0.84f, 0.94f, 3);
                Rr(0.36f, 0.04f, 0.64f, 0.22f, 2);
                L(0.32f, 0.44f, 0.68f, 0.44f); L(0.32f, 0.6f, 0.68f, 0.6f); L(0.32f, 0.76f, 0.54f, 0.76f);
                break;
            case "wallet":
                Rr(0.06f, 0.22f, 0.94f, 0.88f, 3);
                g.DrawLines(pen, new[] { P(0.16f, 0.22f), P(0.66f, 0.08f), P(0.74f, 0.22f) });
                Rr(0.62f, 0.44f, 0.94f, 0.66f, 2);
                break;
            case "chart":
                L(0.08f, 0.92f, 0.92f, 0.92f);
                L(0.24f, 0.92f, 0.24f, 0.56f); L(0.44f, 0.92f, 0.44f, 0.3f); L(0.64f, 0.92f, 0.64f, 0.46f); L(0.84f, 0.92f, 0.84f, 0.14f);
                break;
            case "users":
                g.DrawEllipse(pen, x + w * 0.24f, y + h * 0.08f, w * 0.32f, h * 0.32f);
                g.DrawArc(pen, x + w * 0.06f, y + h * 0.5f, w * 0.68f, h * 0.7f, 180, 180);
                g.DrawArc(pen, x + w * 0.58f, y + h * 0.14f, w * 0.26f, h * 0.26f, 250, 220);
                g.DrawArc(pen, x + w * 0.66f, y + h * 0.52f, w * 0.34f, h * 0.6f, 270, 90);
                break;
            case "monitor":
                Rr(0.06f, 0.1f, 0.94f, 0.68f, 3);
                L(0.5f, 0.68f, 0.5f, 0.86f); L(0.3f, 0.9f, 0.7f, 0.9f);
                g.DrawLines(pen, new[] { P(0.3f, 0.45f), P(0.42f, 0.33f), P(0.54f, 0.43f), P(0.7f, 0.27f) });
                break;
            case "shield":
                g.DrawLines(pen, new[] { P(0.5f, 0.05f), P(0.88f, 0.2f), P(0.88f, 0.48f) });
                g.DrawBezier(pen, P(0.88f, 0.48f), P(0.88f, 0.74f), P(0.68f, 0.88f), P(0.5f, 0.96f));
                g.DrawBezier(pen, P(0.5f, 0.96f), P(0.32f, 0.88f), P(0.12f, 0.74f), P(0.12f, 0.48f));
                g.DrawLines(pen, new[] { P(0.12f, 0.48f), P(0.12f, 0.2f), P(0.5f, 0.05f) });
                g.DrawLines(pen, new[] { P(0.34f, 0.5f), P(0.46f, 0.62f), P(0.68f, 0.4f) });
                break;
            case "shop":
                g.DrawLines(pen, new[] { P(0.08f, 0.36f), P(0.18f, 0.1f), P(0.82f, 0.1f), P(0.92f, 0.36f), P(0.08f, 0.36f) });
                g.DrawLines(pen, new[] { P(0.16f, 0.36f), P(0.16f, 0.9f), P(0.84f, 0.9f), P(0.84f, 0.36f) });
                g.DrawLines(pen, new[] { P(0.4f, 0.9f), P(0.4f, 0.62f), P(0.6f, 0.62f), P(0.6f, 0.9f) });
                break;
        }
    }
}
