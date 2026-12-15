using System.Data;
using Common;
using Microsoft.Data.SqlClient;
using Server.Data;
using Server.Services;

namespace Server.Handlers;

/// <summary>
/// IMPORT_STOCK
///   data = { productId: int, quantity: int, importPrice?: decimal, note?: string }
///   -> STOCK_IMPORTED: data = { productId, name, addedQty, newStock, importPrice }
/// </summary>
public sealed class ImportStockHandler : IMessageHandler
{
    public string[]? AllowedRoles => new[] { Roles.ChuHo };
    private sealed record ImportStockRequest(int ProductId, int Quantity, decimal? ImportPrice, string? Note);

    public string Type => MessageTypes.ImportStock;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var req = request.GetData<ImportStockRequest>()
                  ?? throw new AppException(ErrorCodes.BadRequest, "Thiếu dữ liệu nhập kho.");

        if (req.ProductId <= 0)
            throw new AppException(ErrorCodes.BadRequest, "Sản phẩm nhập kho không hợp lệ.");

        if (req.Quantity <= 0)
            throw new AppException(ErrorCodes.BadRequest, "Số lượng nhập phải lớn hơn 0.");

        if (req.ImportPrice is < 0)
            throw new AppException(ErrorCodes.BadRequest, "Giá nhập không được âm.");

        string name;
        int newStock;
        decimal finalImportPrice;

        await using var conn = await Db.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            string updateSql = req.ImportPrice.HasValue
                ? """
                  UPDATE dbo.SanPham
                  SET TonKho = TonKho + @qty,
                      GiaNhap = @importPrice
                  OUTPUT INSERTED.TenSP, INSERTED.TonKho, INSERTED.GiaNhap
                  WHERE MaSP = @id
                  """
                : """
                  UPDATE dbo.SanPham
                  SET TonKho = TonKho + @qty
                  OUTPUT INSERTED.TenSP, INSERTED.TonKho, INSERTED.GiaNhap
                  WHERE MaSP = @id
                  """;

            await using var cmd = new SqlCommand(updateSql, conn, tx)
                .With("@id", SqlDbType.Int, req.ProductId)
                .With("@qty", SqlDbType.Int, req.Quantity);

            if (req.ImportPrice.HasValue)
                cmd.With("@importPrice", SqlDbType.Decimal, req.ImportPrice.Value);

            await using (var reader = await cmd.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync())
                    throw new AppException(ErrorCodes.BadRequest, $"Không tìm thấy sản phẩm mã {req.ProductId}.");

                name = reader.GetString(0);
                newStock = reader.GetInt32(1);
                finalImportPrice = reader.GetDecimal(2);
            }   // phải đóng reader trước khi chạy lệnh khác / commit trên cùng kết nối

            // Ghi phiếu nhập để trang "Lịch sử nhập hàng" có dữ liệu.
            string? note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
            if (note is { Length: > 200 }) note = note[..200];
            await using (var log = new SqlCommand(
                "INSERT dbo.NhapKho(MaSP, MaNV, SoLuong, GiaNhap, GhiChu) VALUES (@id, @nv, @qty, @gia, @note)", conn, tx)
                .With("@id", SqlDbType.Int, req.ProductId)
                .With("@nv", SqlDbType.Int, session.UserId)
                .With("@qty", SqlDbType.Int, req.Quantity)
                .With("@gia", SqlDbType.Decimal, finalImportPrice)
                .With("@note", SqlDbType.NVarChar, (object?)note ?? DBNull.Value, 200))
            {
                await log.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
        }
        catch
        {
            try { await tx.RollbackAsync(); } catch { }
            throw;
        }

        _ = Task.Run(async () =>
        {
            await ctx.Sessions.BroadcastAsync(
                Message.Create(MessageTypes.StockUpdated, new { productId = req.ProductId, newQty = newStock }));
        });

        return Message.Create(
            "STOCK_IMPORTED",
            new
            {
                productId = req.ProductId,
                name,
                addedQty = req.Quantity,
                newStock,
                importPrice = finalImportPrice
            },
            request.RequestId);
    }
}