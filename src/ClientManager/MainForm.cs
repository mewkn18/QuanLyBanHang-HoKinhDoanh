using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common;
using QLBH.Ui;
using Message = Common.Message;

namespace ClientManager;

/// <summary>
/// Màn hình chính của Chủ hộ (dashboard).
///  - Thanh tiêu đề: tên người dùng, địa chỉ server, trạng thái kết nối (kiểm tra mỗi 2 giây).
///  - 3 ô số liệu: doanh thu hôm nay, số đơn hôm nay, số mặt hàng sắp hết.
///    Tự tải lại khi server đẩy NEW_ORDER_NOTIFY / STOCK_UPDATED (không cần bấm làm mới).
///  - 5 ô chức năng: Sản phẩm (Q2), Kho (Q3), Báo cáo (Q4), Nhân viên (Q5), Công nợ.
///  - Khung "Hoạt động trực tiếp": nhật ký các sự kiện server đẩy xuống.
/// Form viết thuần bằng code (không có file Designer).
/// </summary>
public class MainForm : Form
{
    private sealed record ReportDto(int InvoiceCount, decimal Revenue, decimal CashIn);
    private sealed record ProductListDto(List<ProductDto>? Items);
    private sealed record ProductDto(int ProductId, string Name, int Stock, int MinStock);
    private sealed record NewOrderDto(int OrderId, decimal Total, string? PaymentMethod, string? Cashier);

    private readonly Label _lblConn = new();
    private readonly Label _kpiRevenue = new();
    private readonly Label _kpiOrders = new();
    private readonly Label _kpiLowStock = new();
    private readonly Label _kpiLowStockNote = new();
    private readonly ListView _feed = new();
    private readonly System.Windows.Forms.Timer _connTimer = new() { Interval = 2000 };

    private readonly Dictionary<Type, Form> _children = new();
    private bool _refreshing;
    private bool _refreshAgain;

    public MainForm()
    {
        Text = "Quản lý bán hàng - Chủ hộ";
        ClientSize = new Size(1100, 700);
        MinimumSize = new Size(1000, 660);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UiTheme.Surface;
        Font = new Font(UiTheme.FontFamily, 10F);

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 20, 24, 20) };
        body.Controls.Add(BuildFeed());     // Dock Fill: thêm trước để nằm dưới cùng
        body.Controls.Add(BuildTiles());    // Dock Top
        body.Controls.Add(BuildKpis());     // Dock Top
        Controls.Add(body);
        Controls.Add(BuildHeader());

        AppSession.Client.PushMessageReceived += OnPush;
        _connTimer.Tick += (_, _) => UpdateConnectionLabel();
        Shown += async (_, _) =>
        {
            UpdateConnectionLabel();
            _connTimer.Start();
            AddFeed("Đăng nhập", $"{DisplayName()} vào hệ thống quản lý", UiTheme.Primary);
            await RefreshKpisAsync();
        };
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        AppSession.Client.PushMessageReceived -= OnPush;
        _connTimer.Stop();
        _connTimer.Dispose();
        base.OnFormClosed(e);
    }

    private static string DisplayName() =>
        string.IsNullOrWhiteSpace(AppSession.FullName) ? AppSession.Username : AppSession.FullName;

    // ---------- Giao diện ----------

    private Control BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = UiTheme.PrimaryDark, Tag = "no-theme" };

        var title = new Label
        {
            Text = "QUẢN LÝ BÁN HÀNG", AutoSize = true, Location = new Point(24, 14), Tag = "no-theme",
            ForeColor = Color.White, Font = new Font(UiTheme.FontFamily, 18F, FontStyle.Bold),
        };
        var sub = new Label
        {
            Text = $"Xin chào, {DisplayName()}  ·  Chủ hộ", AutoSize = true, Location = new Point(27, 52), Tag = "no-theme",
            ForeColor = Color.FromArgb(191, 219, 254), Font = new Font(UiTheme.FontFamily, 10F),
        };

        _lblConn.AutoSize = false;
        _lblConn.Size = new Size(360, 24);
        _lblConn.TextAlign = ContentAlignment.MiddleRight;
        _lblConn.Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold);
        _lblConn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _lblConn.Tag = "no-theme";

        var server = new Label
        {
            Text = $"Server {AppSession.Host}:{AppSession.Port}", AutoSize = false, Size = new Size(360, 22),
            TextAlign = ContentAlignment.MiddleRight, Anchor = AnchorStyles.Top | AnchorStyles.Right, Tag = "no-theme",
            ForeColor = Color.FromArgb(191, 219, 254), Font = new Font(UiTheme.FontFamily, 9.5F),
        };

        header.Controls.AddRange(new Control[] { title, sub, _lblConn, server });
        header.Layout += (_, _) =>
        {
            _lblConn.Location = new Point(header.Width - 384, 18);
            server.Location = new Point(header.Width - 384, 46);
        };
        return header;
    }

    private Control BuildKpis()
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Top, Height = 132, ColumnCount = 3, RowCount = 1, Padding = new Padding(0, 0, 0, 16) };
        for (int i = 0; i < 3; i++) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));

        row.Controls.Add(KpiCard("DOANH THU HÔM NAY", _kpiRevenue, null, UiTheme.Success), 0, 0);
        row.Controls.Add(KpiCard("SỐ ĐƠN HÔM NAY", _kpiOrders, null, UiTheme.Primary), 1, 0);
        row.Controls.Add(KpiCard("SẮP HẾT HÀNG", _kpiLowStock, _kpiLowStockNote, UiTheme.Warning), 2, 0);
        return row;
    }

    private static Control KpiCard(string caption, Label value, Label? note, Color accent)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Card, Margin = new Padding(0, 0, 16, 0), Tag = "no-theme" };
        card.Paint += (_, e) =>
        {
            using var b = new SolidBrush(accent);
            e.Graphics.FillRectangle(b, 0, 0, 5, card.Height);
            ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        };

        var cap = new Label
        {
            Text = caption, AutoSize = true, Location = new Point(22, 14), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 9F, FontStyle.Bold),
        };
        value.Text = "…";
        value.AutoSize = true;
        value.Location = new Point(20, 36);
        value.ForeColor = accent;
        value.Font = new Font(UiTheme.FontFamily, 22F, FontStyle.Bold);
        value.Tag = "no-theme";
        card.Controls.Add(cap);
        card.Controls.Add(value);

        if (note != null)
        {
            note.AutoSize = false;
            note.Location = new Point(22, 80);
            note.Size = new Size(300, 20);
            note.ForeColor = UiTheme.MutedText;
            note.Font = new Font(UiTheme.FontFamily, 9F);
            note.Tag = "no-theme";
            card.Controls.Add(note);
        }
        return card;
    }

    private Control BuildTiles()
    {
        var wrap = new Panel { Dock = DockStyle.Top, Height = 150, Padding = new Padding(0, 0, 0, 16) };
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1 };
        for (int i = 0; i < 5; i++) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));

        row.Controls.Add(Tile("SP", "Sản phẩm", "Thêm, sửa, ngừng bán", () => OpenChild(() => new FrmProducts())), 0, 0);
        row.Controls.Add(Tile("K", "Kho hàng", "Nhập hàng, tồn kho", () => OpenChild(() => new FrmInventory())), 1, 0);
        row.Controls.Add(Tile("BC", "Báo cáo", "Doanh thu, bán chạy", () => OpenChild(() => new FrmReport())), 2, 0);
        row.Controls.Add(Tile("NV", "Nhân viên", "Tài khoản thu ngân", () => OpenChild(() => new FrmStaff())), 3, 0);
        row.Controls.Add(Tile("CN", "Công nợ", "Xem nợ, thu nợ", () => OpenChild(() => new FrmDebts())), 4, 0);
        wrap.Controls.Add(row);
        return wrap;
    }

    private static Control Tile(string icon, string title, string desc, Action onClick)
    {
        var tile = new Panel
        {
            Dock = DockStyle.Fill, BackColor = UiTheme.Card, Margin = new Padding(0, 0, 14, 0),
            Cursor = Cursors.Hand, Tag = "no-theme",
        };
        bool hover = false;
        tile.Paint += (_, e) =>
        {
            Color c = hover ? UiTheme.Primary : UiTheme.Border;
            ControlPaint.DrawBorder(e.Graphics, tile.ClientRectangle, c, hover ? 2 : 1, ButtonBorderStyle.Solid,
                c, hover ? 2 : 1, ButtonBorderStyle.Solid, c, hover ? 2 : 1, ButtonBorderStyle.Solid, c, hover ? 2 : 1, ButtonBorderStyle.Solid);
        };

        // Ô vuông màu có chữ cái đầu (thay cho emoji, vì emoji trên WinForms hiện đơn sắc, khó nhìn)
        var lblIcon = new Label
        {
            Text = icon, AutoSize = false, Location = new Point(18, 16), Size = new Size(44, 44), Tag = "no-theme",
            TextAlign = ContentAlignment.MiddleCenter, BackColor = UiTheme.PrimaryLight, ForeColor = UiTheme.PrimaryDark,
            Font = new Font(UiTheme.FontFamily, 16F, FontStyle.Bold),
        };
        var lblTitle = new Label
        {
            Text = title, AutoSize = true, Location = new Point(18, 70), Tag = "no-theme",
            ForeColor = UiTheme.Text, Font = new Font(UiTheme.FontFamily, 12F, FontStyle.Bold),
        };
        var lblDesc = new Label
        {
            Text = desc, AutoSize = true, Location = new Point(19, 98), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 9F),
        };
        tile.Controls.AddRange(new Control[] { lblIcon, lblTitle, lblDesc });

        void SetHover(bool h)
        {
            hover = h;
            tile.BackColor = h ? Color.FromArgb(239, 246, 255) : UiTheme.Card;
            tile.Invalidate();
        }
        foreach (Control c in new Control[] { tile, lblIcon, lblTitle, lblDesc })
        {
            c.Click += (_, _) => onClick();
            c.MouseEnter += (_, _) => SetHover(true);
            c.MouseLeave += (_, _) =>
            {
                if (!tile.ClientRectangle.Contains(tile.PointToClient(Cursor.Position))) SetHover(false);
            };
        }
        return tile;
    }

    private Control BuildFeed()
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Card, Padding = new Padding(16, 44, 16, 12), Tag = "no-theme" };
        card.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        var cap = new Label
        {
            Text = "● HOẠT ĐỘNG TRỰC TIẾP", AutoSize = true, Location = new Point(16, 14), Tag = "no-theme",
            ForeColor = UiTheme.Success, Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold),
        };
        var hint = new Label
        {
            Text = "Sự kiện server đẩy xuống theo thời gian thực", AutoSize = true, Location = new Point(210, 16), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 9F),
        };

        _feed.Dock = DockStyle.Fill;
        _feed.View = View.Details;
        _feed.FullRowSelect = true;
        _feed.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        _feed.BorderStyle = BorderStyle.None;
        _feed.Font = new Font(UiTheme.FontFamily, 10F);
        _feed.Columns.Add("Thời gian", 110);
        _feed.Columns.Add("Sự kiện", 170);
        _feed.Columns.Add("Chi tiết", 700);

        card.Controls.Add(_feed);
        card.Controls.Add(cap);
        card.Controls.Add(hint);
        return card;
    }

    // ---------- Dữ liệu ----------

    private void UpdateConnectionLabel()
    {
        bool ok = AppSession.Client.IsConnected;
        _lblConn.Text = ok ? "● Đã kết nối" : "● Mất kết nối, đang thử lại…";
        _lblConn.ForeColor = ok ? Color.FromArgb(134, 239, 172) : Color.FromArgb(252, 165, 165);
    }

    /// <summary>Tải lại 3 ô số liệu. Gọi liên tiếp nhiều lần thì gộp lại, không gửi chồng request.</summary>
    private async Task RefreshKpisAsync()
    {
        if (_refreshing) { _refreshAgain = true; return; }
        _refreshing = true;
        try
        {
            do
            {
                _refreshAgain = false;
                string today = DateTime.Today.ToString("yyyy-MM-dd");
                Message rep = await AppSession.Client.SendRequestAsync(MessageTypes.GetReport,
                    new { from = today, to = today, topN = 1 });
                if (rep.Type != MessageTypes.Error && rep.GetData<ReportDto>() is { } r)
                {
                    _kpiRevenue.Text = $"{r.Revenue:N0} đ";
                    _kpiOrders.Text = r.InvoiceCount.ToString("N0");
                }

                Message low = await AppSession.Client.SendRequestAsync(MessageTypes.GetProducts,
                    new { lowStockOnly = true });
                if (low.Type != MessageTypes.Error)
                {
                    var items = low.GetData<ProductListDto>()?.Items ?? new List<ProductDto>();
                    _kpiLowStock.Text = items.Count.ToString();
                    _kpiLowStockNote.Text = items.Count == 0
                        ? "Tồn kho ổn định"
                        : string.Join(", ", items.Take(3).Select(p => $"{p.Name} ({p.Stock})")) + (items.Count > 3 ? "…" : "");
                }
            } while (_refreshAgain);
        }
        catch (Exception ex)
        {
            AddFeed("Lỗi", "Không tải được số liệu: " + ex.Message, UiTheme.Danger);
        }
        finally
        {
            _refreshing = false;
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
                string method = o?.PaymentMethod switch
                {
                    "TRANSFER" => "chuyển khoản",
                    "DEBT" => "ghi nợ",
                    _ => "tiền mặt",
                };
                string detail = o == null ? "Có đơn hàng mới" :
                    $"Đơn #{o.OrderId} · {o.Total:N0} đ · {method}" + (string.IsNullOrEmpty(o.Cashier) ? "" : $" · thu ngân {o.Cashier}");
                AddFeed("Đơn mới", detail, UiTheme.Success);
                UiTheme.ShowToast("Có đơn hàng mới", detail, UiTheme.Success);
                await RefreshKpisAsync();
            }
            else if (msg.Type == MessageTypes.StockUpdated)
            {
                await RefreshKpisAsync();
            }
        }));
    }

    private void AddFeed(string evt, string detail, Color color)
    {
        if (_feed.IsDisposed) return;
        var item = new ListViewItem(new[] { DateTime.Now.ToString("HH:mm:ss"), evt, detail }) { ForeColor = UiTheme.Text };
        item.UseItemStyleForSubItems = false;
        item.SubItems[1].ForeColor = color;
        item.SubItems[1].Font = new Font(_feed.Font, FontStyle.Bold);
        _feed.Items.Insert(0, item);
        while (_feed.Items.Count > 200) _feed.Items.RemoveAt(_feed.Items.Count - 1);
    }

    /// <summary>Mỗi loại cửa sổ chỉ mở một lần; đang mở thì đưa lên trước.</summary>
    private void OpenChild<T>(Func<T> create) where T : Form
    {
        if (_children.TryGetValue(typeof(T), out Form? f) && !f.IsDisposed)
        {
            if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
            f.BringToFront();
            f.Focus();
            return;
        }
        T form = create();
        form.FormClosed += (_, _) => _children.Remove(typeof(T));
        _children[typeof(T)] = form;
        form.Show(this);
    }
}
