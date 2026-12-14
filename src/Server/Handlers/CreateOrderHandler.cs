using System.Data;
using Common;
using Microsoft.Data.SqlClient;
using Server.Data;
using Server.Services;

namespace Server.Handlers;

/// <summary>
/// CREATE_ORDER (F4, F5, F6)
///   data = { items: [ { productId, quantity } ], paymentMethod: "CASH" | "TRANSFER" | "DEBT",
///            customerId: số hoặc null, paidAmount: số tiền khách trả trước (chỉ dùng khi DEBT, mặc định 0) }
///   -> ORDER_OK { orderId, total, paid, debt, items: [ { productId, name, quantity, price, amount } ] }
///
/// Tất cả trong MỘT transaction: trừ kho có điều kiện "TonKho >= số lượng" (hai POS bán cùng lúc
/// mặt hàng cuối cùng thì chỉ một máy thành công), tính tiền theo giá bán trong CSDL (không tin giá client gửi),
/// lưu HoaDon + ChiTietHoaDon. Commit xong mới đẩy STOCK_UPDATED cho mọi client và NEW_ORDER_NOTIFY cho Chủ hộ.
/// </summary>
public sealed class CreateOrderHandler : IMessageHandler
{
    private sealed record OrderItem(int ProductId, int Quantity);
    private sealed record CreateOrderRequest(List<OrderItem>? Items, string? PaymentMethod, int? CustomerId, decimal? PaidAmount);

    public string Type => MessageTypes.CreateOrder;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var req = request.GetData<CreateOrderRequest>()
                  ?? throw new AppException(ErrorCodes.BadRequest, "Thiếu dữ liệu đơn hàng.");

        // Gộp các dòng trùng sản phẩm, bỏ số lượng <= 0.
        var items = (req.Items ?? new())
            .Where(i => i.Quantity > 0)
            .GroupBy(i => i.ProductId)
            .Select(g => new OrderItem(g.Key, g.Sum(i => i.Quantity)))
            .OrderBy(i => i.ProductId)          // khóa dòng theo thứ tự cố định, tránh deadlock giữa hai POS
            .ToList();
        if (items.Count == 0)
            throw new AppException(ErrorCodes.BadRequest, "Giỏ hàng trống.");

        string method = (req.PaymentMethod ?? "CASH").ToUpperInvariant();
        if (method is not ("CASH" or "TRANSFER" or "DEBT"))
            throw new AppException(ErrorCodes.BadRequest, "Hình thức thanh toán không hợp lệ.");
        if (method == "DEBT" && req.CustomerId is null)
            throw new AppException(ErrorCodes.BadRequest, "Ghi nợ phải chọn khách hàng.");

        var lines = new List<(int ProductId, string Name, int Quantity, decimal Price, int NewQty)>();
        int orderId;
        decimal total, paid;

        await using var conn = await Db.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            // 1. Trừ kho từng sản phẩm, đồng thời lấy giá bán và tồn mới.
            foreach (var it in items)
            {
                await using var cmd = new SqlCommand(
                    "UPDATE dbo.SanPham SET TonKho = TonKho - @q " +
                    "OUTPUT INSERTED.TenSP, INSERTED.GiaBan, INSERTED.TonKho " +
                    "WHERE MaSP = @id AND NgungBan = 0 AND TonKho >= @q", conn, tx)
                    .With("@id", SqlDbType.Int, it.ProductId)
                    .With("@q", SqlDbType.Int, it.Quantity);
                await using var r = await cmd.ExecuteReaderAsync();
                if (!await r.ReadAsync())
                {
                    await r.CloseAsync();
                    throw new AppException("OUT_OF_STOCK", await DescribeStockProblemAsync(conn, tx, it));
                }
                lines.Add((it.ProductId, r.GetString(0), it.Quantity, r.GetDecimal(1), r.GetInt32(2)));
            }

            total = lines.Sum(l => l.Price * l.Quantity);
            paid = method == "DEBT" ? Math.Clamp(req.PaidAmount ?? 0, 0, total) : total;

            // 2. Lưu hóa đơn.
            await using (var ins = new SqlCommand(
                "INSERT dbo.HoaDon(MaNV, MaKH, TongTien, DaTra, PhuongThuc) OUTPUT INSERTED.MaHD VALUES (@nv, @kh, @tong, @tra, @pt)", conn, tx)
                .With("@pt", SqlDbType.VarChar, method, 10)
                .With("@nv", SqlDbType.Int, session.UserId)
                .With("@kh", SqlDbType.Int, req.CustomerId)
                .With("@tong", SqlDbType.Decimal, total)
                .With("@tra", SqlDbType.Decimal, paid))
            {
                orderId = (int)(await ins.ExecuteScalarAsync())!;
            }

            // 3. Lưu chi tiết hóa đơn.
            foreach (var l in lines)
            {
                await using var ct = new SqlCommand(
                    "INSERT dbo.ChiTietHoaDon(MaHD, MaSP, SoLuong, DonGia) VALUES (@hd, @sp, @sl, @gia)", conn, tx)
                    .With("@hd", SqlDbType.Int, orderId)
                    .With("@sp", SqlDbType.Int, l.ProductId)
                    .With("@sl", SqlDbType.Int, l.Quantity)
                    .With("@gia", SqlDbType.Decimal, l.Price);
                await ct.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
        }
        catch (SqlException ex) when (ex.Number == 547)   // vi phạm khóa ngoại / CHECK, ví dụ customerId không tồn tại
        {
            await SafeRollbackAsync(tx);
            throw new AppException(ErrorCodes.BadRequest, "Dữ liệu đơn hàng không hợp lệ (khách hàng hoặc sản phẩm không tồn tại).");
        }
        catch
        {
            await SafeRollbackAsync(tx);
            throw;
        }

        Console.WriteLine($"[order] HĐ #{orderId} của {session.Username}: {total:N0}đ ({method}), {lines.Count} mặt hàng");

        // 4. Đẩy thông báo sau khi đã commit. Chạy nền để POS nhận ORDER_OK ngay, không chờ gửi cho mọi máy.
        _ = Task.Run(async () =>
        {
            foreach (var l in lines)
                await ctx.Sessions.BroadcastAsync(
                    Message.Create(MessageTypes.StockUpdated, new { productId = l.ProductId, newQty = l.NewQty }));

            await ctx.Sessions.BroadcastAsync(
                Message.Create(MessageTypes.NewOrderNotify, new
                {
                    orderId, total, paymentMethod = method,
                    cashier = session.FullName, time = DateTime.Now,
                }),
                s => s.Role == Roles.ChuHo);
        });

        return Message.Create(MessageTypes.OrderOk, new
        {
            orderId,
            total,
            paid,
            debt = total - paid,
            items = lines.Select(l => new
            {
                productId = l.ProductId, name = l.Name, quantity = l.Quantity,
                price = l.Price, amount = l.Price * l.Quantity,
            }),
        });
    }

    private static async Task SafeRollbackAsync(SqlTransaction tx)
    {
        try { await tx.RollbackAsync(); } catch { /* transaction đã bị SQL Server hủy sẵn */ }
    }

    /// <summary>Đơn bị từ chối: tìm lý do cụ thể để thu ngân biết sản phẩm nào có vấn đề.</summary>
    private static async Task<string> DescribeStockProblemAsync(SqlConnection conn, SqlTransaction tx, OrderItem it)
    {
        await using var cmd = new SqlCommand(
            "SELECT TenSP, TonKho, NgungBan FROM dbo.SanPham WHERE MaSP = @id", conn, tx)
            .With("@id", SqlDbType.Int, it.ProductId);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return $"Sản phẩm mã {it.ProductId} không tồn tại.";
        if (r.GetBoolean(2)) return $"{r.GetString(0)} đã ngừng bán.";
        return $"{r.GetString(0)} chỉ còn {r.GetInt32(1)}, không đủ {it.Quantity}.";
    }
}
