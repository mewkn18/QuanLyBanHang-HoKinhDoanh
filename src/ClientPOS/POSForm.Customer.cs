using Common;
using ProtocolMessage = Common.Message;

namespace ClientPOS;

/// <summary>
/// Tra cứu / thêm khách hàng cho màn hình thanh toán (CheckoutDialog).
///   GET_CUSTOMERS { keyword }                -> CUSTOMER_LIST { items: [ { id, name, phone, address, debt } ] }
///   SAVE_CUSTOMER { id:null, name, phone }    -> SAVE_CUSTOMER_OK { id }
/// </summary>
public partial class POSForm
{
    private sealed record CustomerDto(int Id, string Name, string? Phone, decimal Debt);
    private sealed record CustomerListDto(List<CustomerDto>? Items);
    private sealed record SaveCustomerOkDto(int Id);
    private sealed record CustomerErrorDto(string? Message);

    private static string DigitsOnly(string? s) => new((s ?? "").Where(char.IsDigit).ToArray());

    /// <summary>Tìm khách có SĐT trùng khớp (bỏ qua dấu cách, dấu chấm). Không thấy thì trả null.</summary>
    private async Task<CheckoutDialog.CustomerInfo?> FindCustomerByPhoneAsync(string phone)
    {
        if (_networkClient is null) return null;
        string want = DigitsOnly(phone);
        ProtocolMessage resp = await _networkClient.SendRequestAsync(MessageTypes.GetCustomers, new { keyword = want });
        if (resp.Type == MessageTypes.Error) return null;

        CustomerDto? c = (resp.GetData<CustomerListDto>()?.Items ?? new List<CustomerDto>())
            .FirstOrDefault(x => DigitsOnly(x.Phone) == want);
        return c == null ? null : new CheckoutDialog.CustomerInfo(c.Id, c.Name, c.Phone, c.Debt);
    }

    /// <summary>Lưu khách mới ngay tại quầy, trả về khách vừa tạo.</summary>
    private async Task<CheckoutDialog.CustomerInfo?> AddCustomerAsync(string name, string phone)
    {
        if (_networkClient is null) return null;
        string p = DigitsOnly(phone);
        ProtocolMessage resp = await _networkClient.SendRequestAsync(MessageTypes.SaveCustomer,
            new { id = (int?)null, name, phone = p.Length == 0 ? null : p, address = (string?)null });
        if (resp.Type == MessageTypes.Error)
            throw new InvalidOperationException(resp.GetData<CustomerErrorDto>()?.Message ?? "Server từ chối yêu cầu.");
        int id = resp.GetData<SaveCustomerOkDto>()?.Id ?? 0;
        return id > 0 ? new CheckoutDialog.CustomerInfo(id, name, p, 0) : null;
    }
}
