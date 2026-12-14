using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common;
using Message = Common.Message;

namespace ClientManager;

/// <summary>
/// Công nợ khách hàng (F6).
///   GET_DEBTS { keyword } -> DEBT_LIST { items: [ { customerId, name, phone, totalDebit, totalPaid, debt } ] }
///   GET_DEBT_DETAIL { customerId } -> DEBT_DETAIL { customerId, name, phone, debt, invoices: [...], payments: [...] }
///   PAY_DEBT { customerId, amount, note } -> PAY_DEBT_OK { debt }  (debt = số nợ còn lại)
/// Form viết thuần bằng code (không có file Designer).
/// </summary>
public sealed class FrmDebts : Form
{
    private sealed record DebtRowDto(int CustomerId, string Name, string? Phone, decimal TotalDebit, decimal TotalPaid, decimal Debt);
    private sealed record DebtListDto(List<DebtRowDto>? Items);
    private sealed record InvoiceDto(int InvoiceId, DateTime Date, decimal Total, decimal Paid, decimal Owed);
    private sealed record PaymentDto(int PaymentId, DateTime Date, decimal Amount, string? Note);
    private sealed record DebtDetailDto(int CustomerId, string Name, string? Phone, decimal Debt,
        List<InvoiceDto>? Invoices, List<PaymentDto>? Payments);
    private sealed record PayOkDto(decimal Debt);
    private sealed record ErrorDto(string? Code, string? Message);

    private readonly TextBox _txtKeyword = new() { PlaceholderText = "Tên hoặc số điện thoại khách" };
    private readonly Button _btnSearch = new() { Text = "Tìm" };
    private readonly DataGridView _gridDebts = NewGrid();
    private readonly Label _lblCustomer = new() { Text = "Chọn một khách hàng để xem chi tiết", Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
    private readonly DataGridView _gridInvoices = NewGrid();
    private readonly DataGridView _gridPayments = NewGrid();
    private readonly NumericUpDown _numAmount = new() { Minimum = 0, Maximum = 1_000_000_000, Increment = 1000, ThousandsSeparator = true };
    private readonly TextBox _txtNote = new() { PlaceholderText = "Ghi chú (không bắt buộc)" };
    private readonly Button _btnPay = new() { Text = "Thu nợ", Enabled = false };
    private readonly Button _btnPayAll = new() { Text = "Trả hết", Enabled = false };

    private DebtDetailDto? _current;
    private bool _loading;

    public FrmDebts()
    {
        Text = "Công nợ khách hàng";
        ClientSize = new Size(1000, 560);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(900, 500);

        // Cột trái: tìm kiếm + danh sách khách đang nợ.
        _txtKeyword.SetBounds(12, 12, 330, 26);
        _btnSearch.SetBounds(348, 11, 80, 28);
        _gridDebts.SetBounds(12, 46, 416, 502);
        _gridDebts.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
        _gridDebts.Columns.Add("colId", "Mã KH");
        _gridDebts.Columns.Add("colName", "Khách hàng");
        _gridDebts.Columns.Add("colPhone", "SĐT");
        _gridDebts.Columns.Add("colDebt", "Còn nợ");
        _gridDebts.Columns["colId"]!.FillWeight = 45;
        _gridDebts.Columns["colDebt"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

        // Cột phải: chi tiết của khách đang chọn.
        var right = new Panel { Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
        right.SetBounds(440, 12, 548, 536);

        _lblCustomer.SetBounds(0, 0, 548, 24);
        var lblInv = new Label { Text = "Hóa đơn ghi nợ" };
        lblInv.SetBounds(0, 32, 300, 18);
        _gridInvoices.SetBounds(0, 52, 548, 170);
        _gridInvoices.Columns.Add("colInv", "Số HĐ");
        _gridInvoices.Columns.Add("colDate", "Ngày");
        _gridInvoices.Columns.Add("colTotal", "Tổng tiền");
        _gridInvoices.Columns.Add("colPaid", "Đã trả");
        _gridInvoices.Columns.Add("colOwed", "Còn nợ");

        var lblPay = new Label { Text = "Lịch sử thu nợ" };
        lblPay.SetBounds(0, 230, 300, 18);
        _gridPayments.SetBounds(0, 250, 548, 170);
        _gridPayments.Columns.Add("colPayId", "Số phiếu");
        _gridPayments.Columns.Add("colPayDate", "Ngày");
        _gridPayments.Columns.Add("colAmount", "Số tiền");
        _gridPayments.Columns.Add("colNote", "Ghi chú");

        var lblAmount = new Label { Text = "Số tiền thu" };
        lblAmount.SetBounds(0, 434, 120, 18);
        _numAmount.SetBounds(0, 454, 180, 26);
        _btnPayAll.SetBounds(188, 453, 80, 28);
        var lblNote = new Label { Text = "Ghi chú" };
        lblNote.SetBounds(0, 486, 120, 18);
        _txtNote.SetBounds(0, 506, 400, 26);
        _btnPay.SetBounds(410, 500, 138, 34);

        right.Controls.AddRange(new Control[]
        {
            _lblCustomer, lblInv, _gridInvoices, lblPay, _gridPayments,
            lblAmount, _numAmount, _btnPayAll, lblNote, _txtNote, _btnPay,
        });
        Controls.AddRange(new Control[] { _txtKeyword, _btnSearch, _gridDebts, right });

        _btnSearch.Click += async (_, _) => await LoadDebtsAsync();
        _txtKeyword.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await LoadDebtsAsync();
        };
        _gridDebts.SelectionChanged += async (_, _) => await LoadDetailForSelectedAsync();
        _btnPayAll.Click += (_, _) => { if (_current != null) _numAmount.Value = Math.Min(_current.Debt, _numAmount.Maximum); };
        _btnPay.Click += async (_, _) => await PayAsync();
        Shown += async (_, _) => await LoadDebtsAsync();
    }

    private static DataGridView NewGrid() => new()
    {
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
    };

    private static string Money(decimal v) => v.ToString("N0") + " đ";

    private async Task LoadDebtsAsync(int? selectCustomerId = null)
    {
        _btnSearch.Enabled = false;
        try
        {
            string keyword = _txtKeyword.Text.Trim();
            Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetDebts,
                new { keyword = keyword.Length == 0 ? null : keyword });
            if (IsError(resp, out string err)) { ShowError(err); return; }

            var rows = resp.GetData<DebtListDto>()?.Items ?? new List<DebtRowDto>();
            _loading = true;
            _gridDebts.Rows.Clear();
            foreach (var d in rows)
            {
                int i = _gridDebts.Rows.Add(d.CustomerId, d.Name, d.Phone ?? "", Money(d.Debt));
                _gridDebts.Rows[i].Tag = d;
            }
            _gridDebts.ClearSelection();
            _loading = false;

            var keep = _gridDebts.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(r => (r.Tag as DebtRowDto)?.CustomerId == selectCustomerId);
            if (keep != null) keep.Selected = true;
            else ClearDetail(rows.Count == 0 ? "Không có khách hàng nào đang nợ" : "Chọn một khách hàng để xem chi tiết");
        }
        catch (Exception ex)
        {
            ShowError("Không tải được danh sách công nợ: " + ex.Message);
        }
        finally
        {
            _loading = false;
            _btnSearch.Enabled = true;
        }
    }

    private async Task LoadDetailForSelectedAsync()
    {
        if (_loading || _gridDebts.SelectedRows.Count == 0 || _gridDebts.SelectedRows[0].Tag is not DebtRowDto row) return;
        try
        {
            Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.GetDebtDetail,
                new { customerId = row.CustomerId });
            if (IsError(resp, out string err)) { ShowError(err); return; }

            var d = resp.GetData<DebtDetailDto>();
            if (d == null) return;
            _current = d;

            _lblCustomer.Text = $"{d.Name}{(string.IsNullOrEmpty(d.Phone) ? "" : " - " + d.Phone)}  |  Còn nợ: {Money(d.Debt)}";

            _gridInvoices.Rows.Clear();
            foreach (var inv in d.Invoices ?? new List<InvoiceDto>())
                _gridInvoices.Rows.Add(inv.InvoiceId, inv.Date.ToString("dd/MM/yyyy HH:mm"),
                    Money(inv.Total), Money(inv.Paid), Money(inv.Owed));

            _gridPayments.Rows.Clear();
            foreach (var p in d.Payments ?? new List<PaymentDto>())
                _gridPayments.Rows.Add(p.PaymentId, p.Date.ToString("dd/MM/yyyy HH:mm"), Money(p.Amount), p.Note ?? "");

            _numAmount.Value = 0;
            _btnPay.Enabled = _btnPayAll.Enabled = d.Debt > 0;
        }
        catch (Exception ex)
        {
            ShowError("Không tải được chi tiết công nợ: " + ex.Message);
        }
    }

    private void ClearDetail(string title)
    {
        _current = null;
        _lblCustomer.Text = title;
        _gridInvoices.Rows.Clear();
        _gridPayments.Rows.Clear();
        _numAmount.Value = 0;
        _btnPay.Enabled = _btnPayAll.Enabled = false;
    }

    private async Task PayAsync()
    {
        if (_current == null) return;
        decimal amount = decimal.Truncate(_numAmount.Value);
        if (amount <= 0) { ShowError("Nhập số tiền thu lớn hơn 0."); return; }
        if (amount > _current.Debt) { ShowError($"Khách chỉ còn nợ {Money(_current.Debt)}."); return; }

        var confirm = MessageBox.Show(this, $"Thu {Money(amount)} của {_current.Name}?", "Xác nhận thu nợ",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        _btnPay.Enabled = false;
        int customerId = _current.CustomerId;
        try
        {
            string note = _txtNote.Text.Trim();
            Message resp = await AppSession.Client.SendRequestAsync(MessageTypes.PayDebt,
                new { customerId, amount, note = note.Length == 0 ? null : note });
            if (IsError(resp, out string err)) { ShowError(err); return; }

            decimal left = resp.GetData<PayOkDto>()?.Debt ?? 0;
            _txtNote.Text = "";
            MessageBox.Show(this, $"Đã thu {Money(amount)}. Còn nợ: {Money(left)}.", "Thu nợ thành công",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            await LoadDebtsAsync(customerId);
        }
        catch (Exception ex)
        {
            ShowError("Không thu nợ được: " + ex.Message);
        }
        finally
        {
            _btnPay.Enabled = _current is { Debt: > 0 };
        }
    }

    private static bool IsError(Message resp, out string message)
    {
        message = "";
        if (resp.Type != MessageTypes.Error) return false;
        message = resp.GetData<ErrorDto>()?.Message ?? "Server từ chối yêu cầu.";
        return true;
    }

    private void ShowError(string text) =>
        MessageBox.Show(this, text, "Công nợ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
