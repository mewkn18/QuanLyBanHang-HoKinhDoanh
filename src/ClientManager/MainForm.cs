using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common;
using Message = Common.Message;

namespace ClientManager;

public class MainForm : Form
{
    private readonly Button _btnProducts = new() { Text = "Sản phẩm" };
    private readonly Button _btnInventory = new() { Text = "Kho" };
    private readonly Button _btnReport = new() { Text = "Báo cáo (Q4)" };
    private readonly Button _btnQ5 = new() { Text = "Q5 (Nếu kịp)" };
    private readonly Label _lblStatus = new() { Text = "Trạng thái: Menu quản lý chính" };
    private readonly TextBox _log = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical
    };

    private FrmProducts? _frmProducts;
    private FrmInventory? _frmInventory;

    public MainForm()
    {
        Text = "Client Quản lý - Menu chính";
        ClientSize = new Size(520, 380);
        StartPosition = FormStartPosition.CenterScreen;

        _lblStatus.SetBounds(15, 14, 490, 22);

        _btnProducts.SetBounds(15, 45, 115, 36);
        _btnInventory.SetBounds(140, 45, 115, 36);
        _btnReport.SetBounds(265, 45, 115, 36);
        _btnQ5.SetBounds(390, 45, 115, 36);

        _log.SetBounds(15, 95, 490, 270);

        Controls.AddRange(new Control[]
        {
            _lblStatus,
            _btnProducts,
            _btnInventory,
            _btnReport,
            _btnQ5,
            _log
        });

        _btnProducts.Click += (_, _) => OpenProductsForm();
        _btnInventory.Click += (_, _) => OpenInventoryForm();
        _btnReport.Click += async (_, _) => await RequestReportAsync();
        _btnQ5.Click += (_, _) =>
            MessageBox.Show(this, "Tính năng Q5 sẽ bổ sung nếu kịp tiến độ.", "Q5",
                MessageBoxButtons.OK, MessageBoxIcon.Information);

        AppSession.Client.PushMessageReceived += OnMainPushMessageReceived;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        AppSession.Client.PushMessageReceived -= OnMainPushMessageReceived;
        base.OnFormClosed(e);
    }

    private void OpenProductsForm()
    {
        if (_frmProducts == null || _frmProducts.IsDisposed)
        {
            _frmProducts = new FrmProducts();
            _frmProducts.FormClosed += (_, _) => _frmProducts = null;
            _frmProducts.Show();
        }
        else
        {
            if (_frmProducts.WindowState == FormWindowState.Minimized)
                _frmProducts.WindowState = FormWindowState.Normal;
            _frmProducts.BringToFront();
            _frmProducts.Focus();
        }
    }

    private void OpenInventoryForm()
    {
        if (_frmInventory == null || _frmInventory.IsDisposed)
        {
            _frmInventory = new FrmInventory();
            _frmInventory.FormClosed += (_, _) => _frmInventory = null;
            _frmInventory.Show();
        }
        else
        {
            if (_frmInventory.WindowState == FormWindowState.Minimized)
                _frmInventory.WindowState = FormWindowState.Normal;
            _frmInventory.BringToFront();
            _frmInventory.Focus();
        }
    }

    private async Task RequestReportAsync()
    {
        using var dialog = new ReportFilterDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        string from = dialog.FromDate.ToString("yyyy-MM-dd");
        string to = dialog.ToDate.ToString("yyyy-MM-dd");
        int topN = dialog.TopN;

        _btnReport.Enabled = false;
        try
        {
            if (!AppSession.Client.IsConnected)
            {
                MessageBox.Show(this, "Chưa kết nối tới Server.", "Q4 - Báo cáo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Message resp = await AppSession.Client.SendRequestAsync(
                "GET_REPORT",
                new { from, to, topN });

            if (string.Equals(resp.Type, MessageTypes.Error, StringComparison.OrdinalIgnoreCase))
            {
                string errMsg = ExtractErrorMessage(resp.Data) ?? "Server từ chối yêu cầu báo cáo.";
                Log($"[GET_REPORT Lỗi] {errMsg}");
                MessageBox.Show(this, errMsg, "Q4 - Lỗi báo cáo",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            ReportDataDto? report = resp.GetData<ReportDataDto>();
            if (report == null)
            {
                Log($"[GET_REPORT] Type={resp.Type} | Raw={resp.Data}");
                MessageBox.Show(this, $"Nhận phản hồi ({resp.Type}):\n{resp.Data}", "Q4 - Báo cáo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string summary =
                $"Kỳ: {report.From} -> {report.To} | Số hóa đơn: {report.InvoiceCount}\n" +
                $"Doanh thu (tổng HĐ): {report.Revenue:N0} đ\n" +
                $"Đã trả lúc bán: {report.PaidAtSale:N0} đ\n" +
                $"Nợ phát sinh trong kỳ: {report.DebtCreated:N0} đ\n" +
                $"Tiền thu nợ trong kỳ: {report.DebtCollected:N0} đ\n" +
                $"Thực thu (cashIn): {report.CashIn:N0} đ\n" +
                $"Số ngày (byDay): {report.ByDay?.Count ?? 0} | Top SP: {report.TopProducts?.Count ?? 0}";

            Log($"[REPORT_DATA] {from}..{to} (topN={topN}) | HĐ={report.InvoiceCount} | DoanhThu={report.Revenue} | ThucThu={report.CashIn}");
            MessageBox.Show(this, summary, "Q4 - Báo cáo doanh thu (REPORT_DATA)",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log("[GET_REPORT Lỗi] " + ex.Message);
            MessageBox.Show(this, "Không lấy được báo cáo: " + ex.Message, "Q4 - Lỗi",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnReport.Enabled = true;
        }
    }

    private static string? ExtractErrorMessage(object? data)
    {
        if (data is JsonElement el && el.ValueKind == JsonValueKind.Object)
        {
            if (el.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                return m.GetString();
            if (el.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
                return e.GetString();
        }
        return null;
    }

    private void OnMainPushMessageReceived(Message msg)
    {
        if (!string.Equals(msg.Type, "NEW_ORDER_NOTIFY", StringComparison.OrdinalIgnoreCase))
            return;

        if (!IsHandleCreated || IsDisposed)
            return;

        BeginInvoke(new Action(() =>
        {
            Log("Nhận sự kiện đẩy: NEW_ORDER_NOTIFY");
            MessageBox.Show(
                this,
                "Có đơn mới vừa được tạo từ Server!",
                "Có đơn mới",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }));
    }

    private void Log(string text)
    {
        if (_log.IsDisposed) return;
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
    }

    private sealed class ReportDataDto
    {
        public string? From { get; set; }
        public string? To { get; set; }
        public int InvoiceCount { get; set; }
        public long Revenue { get; set; }
        public long PaidAtSale { get; set; }
        public long DebtCreated { get; set; }
        public long DebtCollected { get; set; }
        public long CashIn { get; set; }
        public List<ReportByDayDto>? ByDay { get; set; }
        public List<TopProductDto>? TopProducts { get; set; }
    }

    private sealed class ReportByDayDto
    {
        public string? Date { get; set; }
        public int Invoices { get; set; }
        public long Revenue { get; set; }
    }

    private sealed class TopProductDto
    {
        public int ProductId { get; set; }
        public string? Name { get; set; }
        public int Quantity { get; set; }
        public long Revenue { get; set; }
    }

    private sealed class ReportFilterDialog : Form
    {
        private readonly DateTimePicker _dtFrom = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd" };
        private readonly DateTimePicker _dtTo = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd" };
        private readonly NumericUpDown _numTopN = new() { Minimum = 1, Maximum = 100, Value = 5 };
        private readonly Button _btnOk = new() { Text = "Xem báo cáo", DialogResult = DialogResult.OK };
        private readonly Button _btnCancel = new() { Text = "Hủy", DialogResult = DialogResult.Cancel };

        public DateTime FromDate => _dtFrom.Value.Date;
        public DateTime ToDate => _dtTo.Value.Date;
        public int TopN => (int)_numTopN.Value;

        public ReportFilterDialog()
        {
            Text = "Tham số báo cáo (GET_REPORT)";
            ClientSize = new Size(310, 175);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;

            DateTime today = DateTime.Today;
            _dtFrom.Value = today.AddDays(-6);
            _dtTo.Value = today;

            Controls.Add(new Label { Text = "Từ ngày:", Left = 15, Top = 18, Width = 80 });
            _dtFrom.SetBounds(105, 15, 185, 25);

            Controls.Add(new Label { Text = "Đến ngày:", Left = 15, Top = 52, Width = 80 });
            _dtTo.SetBounds(105, 49, 185, 25);

            Controls.Add(new Label { Text = "Top N SP:", Left = 15, Top = 86, Width = 80 });
            _numTopN.SetBounds(105, 83, 80, 25);

            _btnOk.SetBounds(105, 125, 95, 30);
            _btnCancel.SetBounds(205, 125, 85, 30);

            Controls.AddRange(new Control[] { _dtFrom, _dtTo, _numTopN, _btnOk, _btnCancel });
            AcceptButton = _btnOk;
            CancelButton = _btnCancel;
        }
    }
}