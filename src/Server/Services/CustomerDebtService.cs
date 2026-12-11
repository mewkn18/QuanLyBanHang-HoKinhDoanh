using System.Data;
using Microsoft.Data.SqlClient;
using Server.Data;

namespace Server.Services;

public record CustomerRow(int Id, string Name, string? Phone, string? Address, decimal Debt);
public record SaveCustomerRequest(int? Id, string Name, string? Phone, string? Address);
public record DebtRow(int CustomerId, string Name, string? Phone, decimal TotalDebit, decimal TotalPaid, decimal Debt);
public record DebtInvoice(int InvoiceId, DateTime Date, decimal Total, decimal Paid, decimal Owed);
public record DebtPayment(int PaymentId, DateTime Date, decimal Amount, string? Note);
public record DebtDetail(int CustomerId, string Name, string? Phone, decimal Debt,
    List<DebtInvoice> Invoices, List<DebtPayment> Payments);

public static class CustomerDebtService
{
    private static string? S(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    private static string Like(string? kw) =>
        "%" + (kw ?? "").Trim().Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";

    public static async Task<List<CustomerRow>> GetCustomersAsync(string? keyword)
    {
        var list = new List<CustomerRow>();
        await using var conn = await Db.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT TOP (200) v.MaKH, v.TenKH, v.SDT, k.DiaChi, v.CongNo " +
            "FROM dbo.vw_CongNoKhach v JOIN dbo.KhachHang k ON k.MaKH = v.MaKH " +
            "WHERE v.TenKH LIKE @k OR v.SDT LIKE @k ORDER BY v.TenKH", conn)
            .With("@k", SqlDbType.NVarChar, Like(keyword), 120);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            list.Add(new CustomerRow(r.GetInt32(0), r.GetString(1), S(r, 2), S(r, 3), r.GetDecimal(4)));
        return list;
    }

    public static async Task<int> SaveCustomerAsync(SaveCustomerRequest q)
    {
        var name = (q.Name ?? "").Trim();
        var phone = string.IsNullOrWhiteSpace(q.Phone) ? null : q.Phone.Trim();
        var addr = string.IsNullOrWhiteSpace(q.Address) ? null : q.Address.Trim();
        if (name.Length == 0 || name.Length > 100)
            throw new AppException("INVALID_INPUT", "Tên khách không được rỗng, tối đa 100 ký tự.");
        if (phone is not null && !System.Text.RegularExpressions.Regex.IsMatch(phone, "^[0-9]{8,15}$"))
            throw new AppException("INVALID_INPUT", "Số điện thoại gồm 8–15 chữ số.");
        if (addr is { Length: > 200 })
            throw new AppException("INVALID_INPUT", "Địa chỉ tối đa 200 ký tự.");

        try
        {
            await using var conn = await Db.OpenAsync();
            if (q.Id is null)
            {
                await using var ins = new SqlCommand(
                    "INSERT dbo.KhachHang(TenKH, SDT, DiaChi) OUTPUT INSERTED.MaKH VALUES (@n, @p, @a)", conn)
                    .With("@n", SqlDbType.NVarChar, name, 100)
                    .With("@p", SqlDbType.VarChar, phone, 15)
                    .With("@a", SqlDbType.NVarChar, addr, 200);
                return (int)(await ins.ExecuteScalarAsync())!;
            }
            await using var upd = new SqlCommand(
                "UPDATE dbo.KhachHang SET TenKH=@n, SDT=@p, DiaChi=@a WHERE MaKH=@id", conn)
                .With("@id", SqlDbType.Int, q.Id)
                .With("@n", SqlDbType.NVarChar, name, 100)
                .With("@p", SqlDbType.VarChar, phone, 15)
                .With("@a", SqlDbType.NVarChar, addr, 200);
            if (await upd.ExecuteNonQueryAsync() == 0)
                throw new AppException("NOT_FOUND", "Không tìm thấy khách hàng.");
            return q.Id.Value;
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            throw new AppException("PHONE_EXISTS", "Số điện thoại đã thuộc khách khác.");
        }
    }

    public static async Task<List<DebtRow>> GetDebtListAsync(string? keyword)
    {
        var list = new List<DebtRow>();
        await using var conn = await Db.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT MaKH, TenKH, SDT, TongGhiNo, TongDaThu, CongNo FROM dbo.vw_CongNoKhach " +
            "WHERE CongNo > 0 AND (TenKH LIKE @k OR SDT LIKE @k) ORDER BY CongNo DESC", conn)
            .With("@k", SqlDbType.NVarChar, Like(keyword), 120);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            list.Add(new DebtRow(r.GetInt32(0), r.GetString(1), S(r, 2), r.GetDecimal(3), r.GetDecimal(4), r.GetDecimal(5)));
        return list;
    }

    public static async Task<DebtDetail> GetDebtDetailAsync(int customerId)
    {
        await using var conn = await Db.OpenAsync();

        string name; string? phone; decimal debt;
        await using (var h = new SqlCommand(
            "SELECT TenKH, SDT, CongNo FROM dbo.vw_CongNoKhach WHERE MaKH = @id", conn)
            .With("@id", SqlDbType.Int, customerId))
        await using (var r = await h.ExecuteReaderAsync())
        {
            if (!await r.ReadAsync()) throw new AppException("NOT_FOUND", "Không tìm thấy khách hàng.");
            name = r.GetString(0); phone = S(r, 1); debt = r.GetDecimal(2);
        }

        var invoices = new List<DebtInvoice>();
        await using (var c = new SqlCommand(
            "SELECT MaHD, NgayLap, TongTien, DaTra, ConNo FROM dbo.HoaDon " +
            "WHERE MaKH = @id AND ConNo > 0 ORDER BY NgayLap", conn).With("@id", SqlDbType.Int, customerId))
        await using (var r = await c.ExecuteReaderAsync())
            while (await r.ReadAsync())
                invoices.Add(new DebtInvoice(r.GetInt32(0), r.GetDateTime(1), r.GetDecimal(2), r.GetDecimal(3), r.GetDecimal(4)));

        var payments = new List<DebtPayment>();
        await using (var c = new SqlCommand(
            "SELECT MaPT, NgayThu, SoTien, GhiChu FROM dbo.PhieuThuNo WHERE MaKH = @id ORDER BY NgayThu DESC", conn)
            .With("@id", SqlDbType.Int, customerId))
        await using (var r = await c.ExecuteReaderAsync())
            while (await r.ReadAsync())
                payments.Add(new DebtPayment(r.GetInt32(0), r.GetDateTime(1), r.GetDecimal(2), S(r, 3)));

        return new DebtDetail(customerId, name, phone, debt, invoices, payments);
    }

    public static async Task<decimal> PayDebtAsync(UserInfo actor, int customerId, decimal amount, string? note)
    {
        if (amount <= 0 || amount != decimal.Truncate(amount))
            throw new AppException("INVALID_INPUT", "Số tiền phải là số nguyên dương.");
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is { Length: > 200 })
            throw new AppException("INVALID_INPUT", "Ghi chú tối đa 200 ký tự.");

        await using var conn = await Db.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

        await using (var lk = new SqlCommand(
            "SELECT 1 FROM dbo.KhachHang WITH (UPDLOCK, HOLDLOCK) WHERE MaKH = @id", conn, tx)
            .With("@id", SqlDbType.Int, customerId))
            if (await lk.ExecuteScalarAsync() is null)
                throw new AppException("NOT_FOUND", "Không tìm thấy khách hàng.");

        decimal debt;
        await using (var q = new SqlCommand(
            "SELECT CongNo FROM dbo.vw_CongNoKhach WHERE MaKH = @id", conn, tx)
            .With("@id", SqlDbType.Int, customerId))
            debt = (decimal)(await q.ExecuteScalarAsync())!;

        if (amount > debt)
            throw new AppException("AMOUNT_EXCEEDS_DEBT", $"Số tiền vượt công nợ hiện tại ({debt:N0}).");

        await using (var ins = new SqlCommand(
            "INSERT dbo.PhieuThuNo(MaKH, MaNV, SoTien, GhiChu) VALUES (@k, @nv, @s, @g)", conn, tx)
            .With("@k", SqlDbType.Int, customerId)
            .With("@nv", SqlDbType.Int, actor.Id)
            .With("@s", SqlDbType.Decimal, amount)
            .With("@g", SqlDbType.NVarChar, note, 200))
            await ins.ExecuteNonQueryAsync();

        await tx.CommitAsync();
        return debt - amount;
    }
}