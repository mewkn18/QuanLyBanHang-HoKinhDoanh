using System.Data;
using Microsoft.Data.SqlClient;
using Server.Data;

namespace Server.Services;

public record ReportDay(DateOnly Date, int Invoices, decimal Revenue);
public record ReportProduct(int ProductId, string Name, int Quantity, decimal Revenue);
public record ReportResult(DateOnly From, DateOnly To, int InvoiceCount, decimal Revenue,
    decimal PaidAtSale, decimal DebtCreated, decimal DebtCollected, decimal CashIn,
    List<ReportDay> ByDay, List<ReportProduct> TopProducts);

public static class ReportService
{
    public static async Task<ReportResult> GetReportAsync(DateOnly from, DateOnly to, int topN)
    {
        if (from == default || to == default)
            throw new AppException("INVALID_INPUT", "Chọn ngày bắt đầu và ngày kết thúc.");
        if (to < from)
            throw new AppException("INVALID_INPUT", "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu.");
        if (to.DayNumber - from.DayNumber > 366)
            throw new AppException("INVALID_INPUT", "Chỉ xem tối đa 367 ngày một lần.");
        topN = Math.Clamp(topN <= 0 ? 10 : topN, 1, 50);

        var f = from.ToDateTime(TimeOnly.MinValue);
        var t = to.AddDays(1).ToDateTime(TimeOnly.MinValue);   // nửa mở: NgayLap < t

        await using var conn = await Db.OpenAsync();

        int count; decimal revenue, paid, debt;
        await using (var c = new SqlCommand(
            "SELECT COUNT(*), ISNULL(SUM(TongTien),0), ISNULL(SUM(DaTra),0), ISNULL(SUM(ConNo),0) " +
            "FROM dbo.HoaDon WHERE NgayLap >= @f AND NgayLap < @t", conn)
            .With("@f", SqlDbType.DateTime2, f).With("@t", SqlDbType.DateTime2, t))
        await using (var r = await c.ExecuteReaderAsync())
        {
            await r.ReadAsync();
            count = r.GetInt32(0); revenue = r.GetDecimal(1); paid = r.GetDecimal(2); debt = r.GetDecimal(3);
        }

        decimal collected;
        await using (var c = new SqlCommand(
            "SELECT ISNULL(SUM(SoTien),0) FROM dbo.PhieuThuNo WHERE NgayThu >= @f AND NgayThu < @t", conn)
            .With("@f", SqlDbType.DateTime2, f).With("@t", SqlDbType.DateTime2, t))
            collected = (decimal)(await c.ExecuteScalarAsync())!;

        var byDay = new List<ReportDay>();
        await using (var c = new SqlCommand(
            "SELECT CAST(NgayLap AS DATE) AS Ngay, COUNT(*), SUM(TongTien) FROM dbo.HoaDon " +
            "WHERE NgayLap >= @f AND NgayLap < @t GROUP BY CAST(NgayLap AS DATE) ORDER BY Ngay", conn)
            .With("@f", SqlDbType.DateTime2, f).With("@t", SqlDbType.DateTime2, t))
        await using (var r = await c.ExecuteReaderAsync())
            while (await r.ReadAsync())
                byDay.Add(new ReportDay(DateOnly.FromDateTime(r.GetDateTime(0)), r.GetInt32(1), r.GetDecimal(2)));

        var top = new List<ReportProduct>();
        await using (var c = new SqlCommand(
            "SELECT TOP (@n) s.MaSP, s.TenSP, SUM(ct.SoLuong), SUM(ct.ThanhTien) " +
            "FROM dbo.ChiTietHoaDon ct " +
            "JOIN dbo.HoaDon h ON h.MaHD = ct.MaHD " +
            "JOIN dbo.SanPham s ON s.MaSP = ct.MaSP " +
            "WHERE h.NgayLap >= @f AND h.NgayLap < @t " +
            "GROUP BY s.MaSP, s.TenSP ORDER BY SUM(ct.ThanhTien) DESC", conn)
            .With("@n", SqlDbType.Int, topN)
            .With("@f", SqlDbType.DateTime2, f).With("@t", SqlDbType.DateTime2, t))
        await using (var r = await c.ExecuteReaderAsync())
            while (await r.ReadAsync())
                top.Add(new ReportProduct(r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetDecimal(3)));

        return new ReportResult(from, to, count, revenue, paid, debt, collected, paid + collected, byDay, top);
    }
}