using System.Data;
using Common;
using Microsoft.Data.SqlClient;
using Server.Data;
using Server.Services;

namespace Server.Handlers;

// =====================================================================================
// Các chức năng thêm cho Chủ hộ (chỉ ĐỌC dữ liệu, không đổi giao thức / handler có sẵn):
//   GET_ORDERS        { from, to }   -> ORDER_LIST   { items: [ { orderId, time, cashier, customer, total, paid, debt, itemCount } ] }
//   GET_ORDER_DETAIL  { orderId }    -> ORDER_DETAIL { orderId, time, cashier, customer, total, paid, debt, items: [...] }
//   GET_IMPORTS       { from, to }   -> IMPORT_LIST  { items: [ { importId, time, product, quantity, price, amount, staff, note } ] }
//   GET_SESSIONS      {}             -> SESSION_LIST { items: [ { id, endpoint, username, fullName, role, connectedAt, isMe } ] }
//   GET_LOGIN_LOG     { from, to }   -> LOGIN_LOG    { items: [ { time, username, action, ip } ] }
// from / to dạng "yyyy-MM-dd" (bao gồm cả ngày "to"). Bỏ trống: 7 ngày gần nhất.
// =====================================================================================

internal record DateRange(string? From, string? To)
{
    public (DateTime From, DateTime ToExclusive) Resolve()
    {
        DateTime to = DateTime.TryParse(To, out var t) ? t.Date : DateTime.Today;
        DateTime from = DateTime.TryParse(From, out var f) ? f.Date : to.AddDays(-6);
        if (from > to) (from, to) = (to, from);
        return (from, to.AddDays(1));
    }
}

public sealed class GetOrdersHandler : IMessageHandler
{
    public string Type => MessageTypes.GetOrders;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var (from, to) = (HandlerHelper.Opt<DateRange>(request) ?? new DateRange(null, null)).Resolve();
        var items = new List<object>();
        await using var conn = await Db.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT h.MaHD, h.NgayLap, nv.HoTen, kh.TenKH, h.TongTien, h.DaTra, h.ConNo, " +
            "       (SELECT ISNULL(SUM(c.SoLuong),0) FROM dbo.ChiTietHoaDon c WHERE c.MaHD = h.MaHD) " +
            "FROM dbo.HoaDon h JOIN dbo.NhanVien nv ON nv.MaNV = h.MaNV LEFT JOIN dbo.KhachHang kh ON kh.MaKH = h.MaKH " +
            "WHERE h.NgayLap >= @f AND h.NgayLap < @t ORDER BY h.NgayLap DESC", conn)
            .With("@f", SqlDbType.DateTime2, from)
            .With("@t", SqlDbType.DateTime2, to);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            items.Add(new
            {
                orderId = r.GetInt32(0),
                time = r.GetDateTime(1),
                cashier = r.GetString(2),
                customer = r.IsDBNull(3) ? null : r.GetString(3),
                total = r.GetDecimal(4),
                paid = r.GetDecimal(5),
                debt = r.GetDecimal(6),
                itemCount = r.GetInt32(7),
            });
        return Message.Create(MessageTypes.OrderList, new { items });
    }
}

public sealed class GetOrderDetailHandler : IMessageHandler
{
    private sealed record Req(int OrderId);
    public string Type => MessageTypes.GetOrderDetail;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        int id = HandlerHelper.Need<Req>(request).OrderId;
        await using var conn = await Db.OpenAsync();

        object? head = null;
        await using (var cmd = new SqlCommand(
            "SELECT h.MaHD, h.NgayLap, nv.HoTen, kh.TenKH, kh.SDT, h.TongTien, h.DaTra, h.ConNo " +
            "FROM dbo.HoaDon h JOIN dbo.NhanVien nv ON nv.MaNV = h.MaNV LEFT JOIN dbo.KhachHang kh ON kh.MaKH = h.MaKH " +
            "WHERE h.MaHD = @id", conn).With("@id", SqlDbType.Int, id))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            if (!await r.ReadAsync()) throw new AppException("NOT_FOUND", $"Không có hóa đơn #{id}.");
            head = new
            {
                orderId = r.GetInt32(0), time = r.GetDateTime(1), cashier = r.GetString(2),
                customer = r.IsDBNull(3) ? null : r.GetString(3), phone = r.IsDBNull(4) ? null : r.GetString(4),
                total = r.GetDecimal(5), paid = r.GetDecimal(6), debt = r.GetDecimal(7),
            };
        }

        var items = new List<object>();
        await using (var cmd = new SqlCommand(
            "SELECT c.MaSP, sp.TenSP, c.SoLuong, c.DonGia, c.ThanhTien FROM dbo.ChiTietHoaDon c " +
            "JOIN dbo.SanPham sp ON sp.MaSP = c.MaSP WHERE c.MaHD = @id ORDER BY sp.TenSP", conn).With("@id", SqlDbType.Int, id))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
                items.Add(new
                {
                    productId = r.GetInt32(0), name = r.GetString(1), quantity = r.GetInt32(2),
                    price = r.GetDecimal(3), amount = r.GetDecimal(4),
                });
        }
        return Message.Create(MessageTypes.OrderDetail, new { order = head, items });
    }
}

public sealed class GetImportsHandler : IMessageHandler
{
    public string Type => MessageTypes.GetImports;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var (from, to) = (HandlerHelper.Opt<DateRange>(request) ?? new DateRange(null, null)).Resolve();
        var items = new List<object>();
        await using var conn = await Db.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT n.MaPN, n.NgayNhap, sp.TenSP, n.SoLuong, n.GiaNhap, n.SoLuong * n.GiaNhap, nv.HoTen, n.GhiChu " +
            "FROM dbo.NhapKho n JOIN dbo.SanPham sp ON sp.MaSP = n.MaSP JOIN dbo.NhanVien nv ON nv.MaNV = n.MaNV " +
            "WHERE n.NgayNhap >= @f AND n.NgayNhap < @t ORDER BY n.NgayNhap DESC", conn)
            .With("@f", SqlDbType.DateTime2, from)
            .With("@t", SqlDbType.DateTime2, to);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            items.Add(new
            {
                importId = r.GetInt32(0), time = r.GetDateTime(1), product = r.GetString(2),
                quantity = r.GetInt32(3), price = r.GetDecimal(4), amount = r.GetDecimal(5),
                staff = r.GetString(6), note = r.IsDBNull(7) ? null : r.GetString(7),
            });
        return Message.Create(MessageTypes.ImportList, new { items });
    }
}

public sealed class GetSessionsHandler : IMessageHandler
{
    public string Type => MessageTypes.GetSessions;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var items = ctx.Sessions.All
            .OrderBy(s => s.ConnectedAt)
            .Select(s => new
            {
                id = s.Id, endpoint = s.Endpoint, username = s.Username, fullName = s.FullName,
                role = s.Role, connectedAt = s.ConnectedAt, isMe = s.Id == session.Id,
            })
            .ToList();
        return Task.FromResult<Message?>(Message.Create(MessageTypes.SessionList, new { items }));
    }
}

public sealed class GetLoginLogHandler : IMessageHandler
{
    public string Type => MessageTypes.GetLoginLog;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var (from, to) = (HandlerHelper.Opt<DateRange>(request) ?? new DateRange(null, null)).Resolve();
        var items = new List<object>();
        await using var conn = await Db.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT TOP (500) ThoiGian, TenDangNhap, HanhDong, DiaChiIP FROM dbo.NhatKyDangNhap " +
            "WHERE ThoiGian >= @f AND ThoiGian < @t ORDER BY ThoiGian DESC", conn)
            .With("@f", SqlDbType.DateTime2, from)
            .With("@t", SqlDbType.DateTime2, to);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            items.Add(new
            {
                time = r.GetDateTime(0), username = r.GetString(1), action = r.GetString(2),
                ip = r.IsDBNull(3) ? null : r.GetString(3),
            });
        return Message.Create(MessageTypes.LoginLog, new { items });
    }
}
