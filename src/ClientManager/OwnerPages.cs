using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common;
using QLBH.Ui;
using Message = Common.Message;

namespace ClientManager;

/// <summary>Khung chung cho các trang danh sách: thanh lọc ngày + thẻ trắng chứa bảng.</summary>
public abstract class ListPage : UserControl
{
    protected static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    protected readonly DateTimePicker DtFrom = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Width = 130 };
    protected readonly DateTimePicker DtTo = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", Width = 130 };
    protected readonly FlowLayoutPanel Toolbar = new() { Dock = DockStyle.Top, Height = 58, WrapContents = false, Padding = new Padding(0, 6, 0, 0), Tag = "no-theme" };
    protected readonly Label Summary = new() { AutoSize = true, Tag = "no-theme" };
    private bool _loading;

    protected ListPage(bool withDates = true)
    {
        BackColor = UiTheme.Surface;
        Font = new Font(UiTheme.FontFamily, 10F);
        Tag = "no-theme";

        if (withDates)
        {
            DtFrom.Value = DateTime.Today.AddDays(-6);
            DtTo.Value = DateTime.Today;
            Toolbar.Controls.Add(Caption("Từ ngày"));
            Toolbar.Controls.Add(DtFrom);
            Toolbar.Controls.Add(Caption("Đến ngày"));
            Toolbar.Controls.Add(DtTo);
            Toolbar.Controls.Add(ToolButton("Xem", true, async () => await ReloadAsync()));
            Toolbar.Controls.Add(ToolButton("Hôm nay", false, async () => { SetRange(0); await ReloadAsync(); }));
            Toolbar.Controls.Add(ToolButton("7 ngày", false, async () => { SetRange(6); await ReloadAsync(); }));
            Toolbar.Controls.Add(ToolButton("30 ngày", false, async () => { SetRange(29); await ReloadAsync(); }));
        }
        else
        {
            Toolbar.Controls.Add(ToolButton("Làm mới", true, async () => await ReloadAsync()));
        }
        Summary.Margin = new Padding(18, 12, 0, 0);
        Summary.ForeColor = UiTheme.MutedText;
        Summary.Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold);
        Toolbar.Controls.Add(Summary);

        VisibleChanged += async (_, _) => { if (Visible) await ReloadAsync(); };
    }

    private void SetRange(int days)
    {
        DtTo.Value = DateTime.Today;
        DtFrom.Value = DateTime.Today.AddDays(-days);
    }

    protected object Range() => new { from = DtFrom.Value.ToString("yyyy-MM-dd"), to = DtTo.Value.ToString("yyyy-MM-dd") };

    protected static Label Caption(string text) => new()
    {
        Text = text, AutoSize = true, Margin = new Padding(0, 12, 6, 0), ForeColor = UiTheme.MutedText, Tag = "no-theme",
    };

    protected static Button ToolButton(string text, bool primary, Func<Task> onClick)
    {
        var b = new Button
        {
            Text = text, AutoSize = false, Size = new Size(primary ? 96 : 84, 36), Margin = new Padding(primary ? 10 : 6, 4, 0, 0),
            FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, Cursor = Cursors.Hand, Tag = "no-theme",
            BackColor = primary ? UiTheme.Primary : UiTheme.Card, ForeColor = primary ? Color.White : UiTheme.PrimaryDark,
            Font = new Font(UiTheme.FontFamily, 9.5F, FontStyle.Bold),
        };
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.BorderColor = UiTheme.Border;
        b.FlatAppearance.MouseOverBackColor = primary ? UiTheme.PrimaryDark : UiTheme.PrimaryLight;
        b.Click += async (_, _) => await onClick();
        return b;
    }

    /// <summary>Thẻ trắng có tiêu đề, chứa một control (thường là bảng).</summary>
    protected static Panel CardWith(string title, Control content, Padding margin)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Card, Margin = margin, Padding = new Padding(1, 46, 1, 1), Tag = "no-theme" };
        card.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        content.Dock = DockStyle.Fill;
        card.Controls.Add(content);
        card.Controls.Add(new Label
        {
            Text = title, AutoSize = true, Location = new Point(16, 14), Tag = "no-theme", UseMnemonic = false,
            ForeColor = UiTheme.Text, Font = new Font(UiTheme.FontFamily, 11F, FontStyle.Bold),
        });
        return card;
    }

    protected static DataGridView NewGrid(params (string Header, float Weight, bool Right)[] cols)
    {
        var g = new DataGridView
        {
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BorderStyle = BorderStyle.None,
        };
        foreach (var (h, w, right) in cols)
        {
            int i = g.Columns.Add("c" + g.Columns.Count, h);
            g.Columns[i].FillWeight = w;
            if (right)
            {
                g.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                g.Columns[i].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
        UiTheme.Apply(g);
        g.Tag = "no-theme";
        g.RowTemplate.Height = 36;
        g.ColumnHeadersHeight = 40;
        g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(248, 250, 252);
        g.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.MutedText;
        return g;
    }

    protected static string Money(decimal v) => v.ToString("N0", Vi) + " đ";

    public async Task ReloadAsync()
    {
        if (_loading) return;
        _loading = true;
        try { await LoadAsync(); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Không tải được dữ liệu: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { _loading = false; }
    }

    protected abstract Task LoadAsync();

    protected static bool IsError(Message m, IWin32Window owner)
    {
        if (m.Type != MessageTypes.Error) return false;
        string msg = m.Data is { ValueKind: System.Text.Json.JsonValueKind.Object } d && d.TryGetProperty("message", out var p)
            ? p.GetString() ?? "" : "Server từ chối yêu cầu.";
        MessageBox.Show(owner, msg, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return true;
    }
}

// ------------------------------------------------------------------ Đơn bán hàng
public sealed class OrdersPage : ListPage
{
    private sealed record OrderRow(int OrderId, DateTime Time, string Cashier, string? Customer, decimal Total, decimal Paid, decimal Debt, int ItemCount);
    private sealed record OrderList(List<OrderRow>? Items);
    private sealed record Head(int OrderId, DateTime Time, string Cashier, string? Customer, string? Phone, decimal Total, decimal Paid, decimal Debt);
    private sealed record Line(int ProductId, string Name, int Quantity, decimal Price, decimal Amount);
    private sealed record Detail(Head? Order, List<Line>? Items);

    private readonly DataGridView _orders = NewGrid(("Số HĐ", 14, false), ("Thời gian", 26, false), ("Thu ngân", 26, false), ("Khách hàng", 26, false), ("SL", 10, true), ("Tổng tiền", 22, true), ("Còn nợ", 18, true));
    private readonly DataGridView _lines = NewGrid(("Sản phẩm", 50, false), ("SL", 12, true), ("Đơn giá", 22, true), ("Thành tiền", 24, true));
    private readonly Label _head = new() { AutoSize = false, Dock = DockStyle.Top, Height = 92, Padding = new Padding(16, 6, 16, 6), Tag = "no-theme", UseMnemonic = false };

    public OrdersPage()
    {
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Tag = "no-theme" };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var detailBox = new Panel { Dock = DockStyle.Fill, Tag = "no-theme" };
        _head.Font = new Font(UiTheme.FontFamily, 10F);
        _head.ForeColor = UiTheme.Text;
        _head.Text = "Chọn một đơn bên trái để xem chi tiết.";
        detailBox.Controls.Add(_lines);
        _lines.Dock = DockStyle.Fill;
        detailBox.Controls.Add(_head);

        split.Controls.Add(CardWith("Danh sách đơn bán hàng", _orders, new Padding(0, 0, 8, 0)), 0, 0);
        split.Controls.Add(CardWith("Chi tiết đơn", detailBox, new Padding(8, 0, 0, 0)), 1, 0);
        Controls.Add(split);
        Controls.Add(Toolbar);

        _orders.SelectionChanged += async (_, _) =>
        {
            if (_orders.CurrentRow?.Tag is OrderRow o) await LoadDetailAsync(o.OrderId);
        };
    }

    protected override async Task LoadAsync()
    {
        Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetOrders, Range());
        if (IsError(resp, this)) return;
        var rows = resp.GetData<OrderList>()?.Items ?? new List<OrderRow>();
        _orders.Rows.Clear();
        foreach (var o in rows)
        {
            int i = _orders.Rows.Add($"#{o.OrderId}", o.Time.ToString("dd/MM HH:mm"), o.Cashier, o.Customer ?? "Khách lẻ",
                o.ItemCount, Money(o.Total), o.Debt > 0 ? Money(o.Debt) : "");
            _orders.Rows[i].Tag = o;
            if (o.Debt > 0) _orders.Rows[i].Cells[6].Style.ForeColor = UiTheme.Warning;
        }
        Summary.Text = $"{rows.Count} đơn  ·  Doanh thu {Money(rows.Sum(r => r.Total))}  ·  Còn nợ {Money(rows.Sum(r => r.Debt))}";
        if (rows.Count == 0) { _lines.Rows.Clear(); _head.Text = "Không có đơn trong khoảng ngày đã chọn."; }
    }

    private async Task LoadDetailAsync(int orderId)
    {
        Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetOrderDetail, new { orderId });
        if (IsError(resp, this)) return;
        var d = resp.GetData<Detail>();
        if (d?.Order is not { } h) return;
        _head.Text = $"Hóa đơn #{h.OrderId}  ·  {h.Time:dd/MM/yyyy HH:mm}\n" +
                     $"Thu ngân: {h.Cashier}   ·   Khách: {h.Customer ?? "Khách lẻ"}{(h.Phone is null ? "" : " (" + h.Phone + ")")}\n" +
                     $"Tổng: {Money(h.Total)}   ·   Đã trả: {Money(h.Paid)}" + (h.Debt > 0 ? $"   ·   Còn nợ: {Money(h.Debt)}" : "");
        _lines.Rows.Clear();
        foreach (var l in d.Items ?? new List<Line>())
            _lines.Rows.Add(l.Name, l.Quantity, Money(l.Price), Money(l.Amount));
    }
}

// ------------------------------------------------------------------ Lịch sử nhập hàng
public sealed class ImportsPage : ListPage
{
    private sealed record Row(int ImportId, DateTime Time, string Product, int Quantity, decimal Price, decimal Amount, string Staff, string? Note);
    private sealed record ListDto(List<Row>? Items);
    private readonly DataGridView _grid = NewGrid(("Số phiếu", 12, false), ("Thời gian", 20, false), ("Sản phẩm", 34, false), ("SL nhập", 12, true), ("Giá nhập", 18, true), ("Thành tiền", 20, true), ("Người nhập", 22, false), ("Ghi chú", 24, false));

    public ImportsPage()
    {
        var wrap = new Panel { Dock = DockStyle.Fill, Tag = "no-theme" };
        wrap.Controls.Add(CardWith("Lịch sử nhập hàng", _grid, new Padding(0)));
        Controls.Add(wrap);
        Controls.Add(Toolbar);
    }

    protected override async Task LoadAsync()
    {
        Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetImports, Range());
        if (IsError(resp, this)) return;
        var rows = resp.GetData<ListDto>()?.Items ?? new List<Row>();
        _grid.Rows.Clear();
        foreach (var r in rows)
            _grid.Rows.Add($"PN{r.ImportId:000}", r.Time.ToString("dd/MM HH:mm"), r.Product, r.Quantity, Money(r.Price), Money(r.Amount), r.Staff, r.Note ?? "");
        Summary.Text = $"{rows.Count} phiếu  ·  {rows.Sum(r => r.Quantity):N0} sản phẩm  ·  Tổng tiền nhập {Money(rows.Sum(r => r.Amount))}";
    }
}

// ------------------------------------------------------------------ Máy đang kết nối
public sealed class SessionsPage : ListPage
{
    private sealed record Row(string Id, string Endpoint, string? Username, string? FullName, string? Role, DateTime ConnectedAt, bool IsMe);
    private sealed record ListDto(List<Row>? Items);
    private readonly DataGridView _grid = NewGrid(("Mã phiên", 12, false), ("Địa chỉ IP : cổng", 22, false), ("Tài khoản", 16, false), ("Họ tên", 22, false), ("Vai trò", 14, false), ("Kết nối lúc", 16, false), ("Thời gian online", 16, true));
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 3000 };

    public SessionsPage() : base(withDates: false)
    {
        var wrap = new Panel { Dock = DockStyle.Fill, Tag = "no-theme" };
        wrap.Controls.Add(CardWith("Các máy đang kết nối tới server (tự làm mới mỗi 3 giây)", _grid, new Padding(0)));
        Controls.Add(wrap);
        Controls.Add(Toolbar);
        _timer.Tick += async (_, _) => { if (Visible) await ReloadAsync(); };
        VisibleChanged += (_, _) => { if (Visible) _timer.Start(); else _timer.Stop(); };
        Disposed += (_, _) => _timer.Dispose();
    }

    protected override async Task LoadAsync()
    {
        Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetSessions, new { });
        if (resp.Type == MessageTypes.Error) { IsError(resp, this); _timer.Stop(); return; }
        var rows = resp.GetData<ListDto>()?.Items ?? new List<Row>();
        int keep = _grid.FirstDisplayedScrollingRowIndex;
        _grid.Rows.Clear();
        foreach (var r in rows)
        {
            TimeSpan up = DateTime.Now - r.ConnectedAt;
            string role = r.Role switch { Roles.ChuHo => "Chủ hộ", Roles.ThuNgan => "Thu ngân", _ => "Chưa đăng nhập" };
            int i = _grid.Rows.Add(r.Id, r.Endpoint + (r.IsMe ? "  (máy này)" : ""), r.Username ?? "—", r.FullName ?? "—", role,
                r.ConnectedAt.ToString("HH:mm:ss"), up.TotalHours >= 1 ? $"{(int)up.TotalHours}g {up.Minutes}p" : $"{up.Minutes}p {up.Seconds}s");
            if (r.IsMe) _grid.Rows[i].DefaultCellStyle.ForeColor = UiTheme.Primary;
            else if (r.Role == null) _grid.Rows[i].DefaultCellStyle.ForeColor = UiTheme.MutedText;
        }
        if (keep >= 0 && keep < _grid.Rows.Count) _grid.FirstDisplayedScrollingRowIndex = keep;
        Summary.Text = $"{rows.Count} kết nối  ·  {rows.Count(r => r.Role == Roles.ThuNgan)} máy bán hàng  ·  {rows.Count(r => r.Role == Roles.ChuHo)} máy quản lý";
    }
}

// ------------------------------------------------------------------ Nhật ký đăng nhập
public sealed class LoginLogPage : ListPage
{
    private sealed record Row(DateTime Time, string Username, string Action, string? Ip);
    private sealed record ListDto(List<Row>? Items);
    private readonly DataGridView _grid = NewGrid(("Thời gian", 24, false), ("Tài khoản", 22, false), ("Hành động", 24, false), ("Địa chỉ IP", 22, false));

    public LoginLogPage()
    {
        var wrap = new Panel { Dock = DockStyle.Fill, Tag = "no-theme" };
        wrap.Controls.Add(CardWith("Nhật ký đăng nhập / đăng xuất", _grid, new Padding(0)));
        Controls.Add(wrap);
        Controls.Add(Toolbar);
    }

    protected override async Task LoadAsync()
    {
        Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetLoginLog, Range());
        if (IsError(resp, this)) return;
        var rows = resp.GetData<ListDto>()?.Items ?? new List<Row>();
        _grid.Rows.Clear();
        foreach (var r in rows)
        {
            string action = r.Action switch { "LOGIN_OK" => "Đăng nhập", "LOGIN_FAIL" => "Đăng nhập SAI", "LOGOUT" => "Đăng xuất", _ => r.Action };
            int i = _grid.Rows.Add(r.Time.ToString("dd/MM/yyyy HH:mm:ss"), r.Username, action, r.Ip ?? "");
            if (r.Action == "LOGIN_FAIL") _grid.Rows[i].DefaultCellStyle.ForeColor = UiTheme.Danger;
        }
        int fails = rows.Count(r => r.Action == "LOGIN_FAIL");
        Summary.Text = $"{rows.Count} sự kiện" + (fails > 0 ? $"  ·  {fails} lần đăng nhập sai" : "");
        Summary.ForeColor = fails > 0 ? UiTheme.Danger : UiTheme.MutedText;
    }
}

/// <summary>Lịch sử kết ca giữa ngày / cuối ngày của các thu ngân (GET_SHIFTS).</summary>
public sealed class ShiftsPage : ListPage
{
    private sealed record Row(int ShiftId, string Type, DateTime From, DateTime To, string Cashier, int OrderCount,
        decimal Revenue, decimal Cash, decimal Transfer, decimal Debt, decimal OpeningCash, decimal ExpectedCash,
        decimal CountedCash, decimal Difference, string? Note);
    private sealed record ListDto(List<Row>? Items);
    private readonly DataGridView _grid = NewGrid(("Ca", 8, false), ("Loại", 14, false), ("Thu ngân", 18, false), ("Thời gian ca", 24, false),
        ("Số đơn", 9, true), ("Doanh thu", 15, true), ("Tiền mặt", 15, true), ("Chuyển khoản", 15, true), ("Ghi nợ", 13, true),
        ("Két dự kiến", 15, true), ("Két thực tế", 15, true), ("Chênh lệch", 14, true), ("Ghi chú", 18, false));

    public ShiftsPage()
    {
        var wrap = new Panel { Dock = DockStyle.Fill, Tag = "no-theme" };
        wrap.Controls.Add(CardWith("Báo cáo kết ca (giữa ngày / cuối ngày) do thu ngân chốt trên máy bán hàng", _grid, new Padding(0)));
        Controls.Add(wrap);
        Controls.Add(Toolbar);
    }

    protected override async Task LoadAsync()
    {
        Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetShifts, Range());
        if (IsError(resp, this)) return;
        var rows = resp.GetData<ListDto>()?.Items ?? new List<Row>();
        _grid.Rows.Clear();
        foreach (var r in rows)
        {
            int i = _grid.Rows.Add($"#{r.ShiftId}", r.Type == "END" ? "Cuối ngày" : "Giữa ngày", r.Cashier,
                $"{r.From:dd/MM HH:mm} → {r.To:HH:mm}", r.OrderCount, Money(r.Revenue), Money(r.Cash), Money(r.Transfer),
                Money(r.Debt), Money(r.ExpectedCash), Money(r.CountedCash),
                r.Difference == 0 ? "Khớp" : (r.Difference > 0 ? "+" : "") + Money(r.Difference), r.Note ?? "");
            var cell = _grid.Rows[i].Cells[11];
            cell.Style.ForeColor = r.Difference == 0 ? UiTheme.Success : r.Difference > 0 ? UiTheme.Warning : UiTheme.Danger;
            cell.Style.Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold);
        }
        decimal lech = rows.Sum(r => r.Difference);
        Summary.Text = $"{rows.Count} lần kết ca  ·  Doanh thu {Money(rows.Sum(r => r.Revenue))}  ·  Tiền mặt {Money(rows.Sum(r => r.Cash))}" +
                       $"  ·  Chuyển khoản {Money(rows.Sum(r => r.Transfer))}" + (lech != 0 ? $"  ·  Tổng chênh lệch {Money(lech)}" : "");
        Summary.ForeColor = rows.Any(r => r.Difference < 0) ? UiTheme.Danger : UiTheme.MutedText;
    }
}
