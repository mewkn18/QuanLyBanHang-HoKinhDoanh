using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common;
using QLBH.Ui;
using Message = Common.Message;

namespace ClientManager;

/// <summary>
/// Q4 - Báo cáo doanh thu (F7).
///   GET_REPORT { from, to, topN } -> REPORT_DATA { from, to, invoiceCount, revenue, paidAtSale, debtCreated,
///                                                 debtCollected, cashIn, byDay: [...], topProducts: [...] }
/// Form viết thuần bằng code (không có file Designer).
/// </summary>
public sealed class FrmReport : Form
{
    private sealed record DayDto(string Date, int Invoices, decimal Revenue);
    private sealed record TopDto(int ProductId, string Name, int Quantity, decimal Revenue);
    private sealed record ReportDto(string From, string To, int InvoiceCount, decimal Revenue, decimal PaidAtSale,
        decimal DebtCreated, decimal DebtCollected, decimal CashIn, List<DayDto>? ByDay, List<TopDto>? TopProducts);
    private sealed record ErrorDto(string? Code, string? Message);

    private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly Button _btnView = new() { Text = "Xem báo cáo" };

    private readonly Label _revenue = new();
    private readonly Label _orders = new();
    private readonly Label _cashIn = new();
    private readonly Label _debt = new();

    private readonly DataGridView _gridDays = NewGrid();
    private readonly DataGridView _gridTop = NewGrid();

    public FrmReport()
    {
        Text = "Báo cáo doanh thu";
        ClientSize = new Size(1040, 640);
        MinimumSize = new Size(960, 600);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.Surface;
        Font = new Font(UiTheme.FontFamily, 10F);

        // Thanh lọc
        var filter = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(20, 16, 20, 0) };
        var lblFrom = new Label { Text = "Từ ngày", AutoSize = true, Location = new Point(20, 22) };
        _dtFrom.SetBounds(86, 18, 130, 28);
        var lblTo = new Label { Text = "Đến ngày", AutoSize = true, Location = new Point(230, 22) };
        _dtTo.SetBounds(302, 18, 130, 28);
        _btnView.SetBounds(446, 16, 130, 32);
        var btnToday = QuickButton("Hôm nay", 590, () => SetRange(DateTime.Today, DateTime.Today));
        var btn7 = QuickButton("7 ngày", 690, () => SetRange(DateTime.Today.AddDays(-6), DateTime.Today));
        var btnMonth = QuickButton("Tháng này", 790, () =>
            SetRange(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today));
        filter.Controls.AddRange(new Control[] { lblFrom, _dtFrom, lblTo, _dtTo, _btnView, btnToday, btn7, btnMonth });

        // 4 ô số liệu
        var kpis = new TableLayoutPanel { Dock = DockStyle.Top, Height = 116, ColumnCount = 4, Padding = new Padding(20, 8, 6, 12) };
        for (int i = 0; i < 4; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        kpis.Controls.Add(Kpi("DOANH THU", _revenue, UiTheme.Success), 0, 0);
        kpis.Controls.Add(Kpi("SỐ HÓA ĐƠN", _orders, UiTheme.Primary), 1, 0);
        kpis.Controls.Add(Kpi("THỰC THU", _cashIn, UiTheme.PrimaryDark), 2, 0);
        kpis.Controls.Add(Kpi("NỢ PHÁT SINH", _debt, UiTheme.Warning), 3, 0);

        // 2 bảng
        var tables = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(20, 0, 20, 20) };
        tables.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
        tables.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
        tables.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _gridDays.Columns.Add("d", "Ngày");
        _gridDays.Columns.Add("n", "Số đơn");
        _gridDays.Columns.Add("r", "Doanh thu");
        _gridDays.Columns["r"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

        _gridTop.Columns.Add("i", "#");
        _gridTop.Columns.Add("p", "Sản phẩm bán chạy");
        _gridTop.Columns.Add("q", "Số lượng");
        _gridTop.Columns.Add("r", "Doanh thu");
        _gridTop.Columns["i"]!.FillWeight = 20;
        _gridTop.Columns["p"]!.FillWeight = 160;
        _gridTop.Columns["r"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

        tables.Controls.Add(Section("DOANH THU THEO NGÀY", _gridDays, new Padding(0, 0, 10, 0)), 0, 0);
        tables.Controls.Add(Section("TOP SẢN PHẨM BÁN CHẠY", _gridTop, new Padding(10, 0, 0, 0)), 1, 0);

        Controls.Add(tables);
        Controls.Add(kpis);
        Controls.Add(filter);

        _dtFrom.Value = DateTime.Today.AddDays(-6);
        _dtTo.Value = DateTime.Today;
        _btnView.Click += async (_, _) => await LoadAsync();
        Shown += async (_, _) => await LoadAsync();
    }

    private Button QuickButton(string text, int x, Action set)
    {
        var b = new Button { Text = text };
        b.SetBounds(x, 16, 92, 32);
        b.Click += async (_, _) => { set(); await LoadAsync(); };
        return b;
    }

    private void SetRange(DateTime from, DateTime to)
    {
        _dtFrom.Value = from;
        _dtTo.Value = to;
    }

    private static DataGridView NewGrid() => new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
    };

    private static Control Kpi(string caption, Label value, Color accent)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Card, Margin = new Padding(0, 0, 14, 0), Tag = "no-theme" };
        card.Paint += (_, e) =>
        {
            using var b = new SolidBrush(accent);
            e.Graphics.FillRectangle(b, 0, 0, 5, card.Height);
            ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        };
        card.Controls.Add(new Label
        {
            Text = caption, AutoSize = true, Location = new Point(20, 12), Tag = "no-theme",
            ForeColor = UiTheme.MutedText, Font = new Font(UiTheme.FontFamily, 9F, FontStyle.Bold),
        });
        value.Text = "…";
        value.AutoSize = true;
        value.Location = new Point(18, 36);
        value.ForeColor = accent;
        value.Font = new Font(UiTheme.FontFamily, 18F, FontStyle.Bold);
        value.Tag = "no-theme";
        card.Controls.Add(value);
        return card;
    }

    private static Control Section(string title, Control content, Padding margin)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Card, Margin = margin, Padding = new Padding(1, 40, 1, 1), Tag = "no-theme" };
        card.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, UiTheme.Border, ButtonBorderStyle.Solid);
        card.Controls.Add(content);
        card.Controls.Add(new Label
        {
            Text = title, AutoSize = true, Location = new Point(14, 12), Tag = "no-theme",
            ForeColor = UiTheme.PrimaryDark, Font = new Font(UiTheme.FontFamily, 10F, FontStyle.Bold),
        });
        return card;
    }

    private async Task LoadAsync()
    {
        if (_dtFrom.Value.Date > _dtTo.Value.Date)
        {
            MessageBox.Show(this, "\"Từ ngày\" phải trước hoặc bằng \"Đến ngày\".", "Báo cáo",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnView.Enabled = false;
        try
        {
            Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetReport, new
            {
                from = _dtFrom.Value.ToString("yyyy-MM-dd"),
                to = _dtTo.Value.ToString("yyyy-MM-dd"),
                topN = 10,
            });
            if (resp.Type == MessageTypes.Error)
            {
                string msg = resp.GetData<ErrorDto>()?.Message ?? "Server từ chối yêu cầu báo cáo.";
                MessageBox.Show(this, msg, "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var r = resp.GetData<ReportDto>();
            if (r == null) return;

            _revenue.Text = $"{r.Revenue:N0} đ";
            _orders.Text = r.InvoiceCount.ToString("N0");
            _cashIn.Text = $"{r.CashIn:N0} đ";
            _debt.Text = $"{r.DebtCreated:N0} đ";

            _gridDays.Rows.Clear();
            foreach (var d in r.ByDay ?? new List<DayDto>())
            {
                string day = DateTime.TryParse(d.Date, out var dt) ? dt.ToString("dd/MM/yyyy") : d.Date;
                _gridDays.Rows.Add(day, d.Invoices, $"{d.Revenue:N0} đ");
            }

            _gridTop.Rows.Clear();
            int rank = 1;
            foreach (var p in r.TopProducts ?? new List<TopDto>())
                _gridTop.Rows.Add(rank++, p.Name, p.Quantity, $"{p.Revenue:N0} đ");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Không tải được báo cáo: " + ex.Message, "Báo cáo",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnView.Enabled = true;
        }
    }
}
