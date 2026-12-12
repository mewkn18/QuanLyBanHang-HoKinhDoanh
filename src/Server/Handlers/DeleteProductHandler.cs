using System.Data;
using Common;
using Microsoft.Data.SqlClient;
using Server.Data;
using Server.Services;

namespace Server.Handlers;

/// <summary>
/// DELETE_PRODUCT
///   data = { productId: int }
///   -> PRODUCT_DELETED: data = { productId, softDeleted }
/// </summary>
public sealed class DeleteProductHandler : IMessageHandler
{
    public string[]? AllowedRoles => new[] { Roles.ChuHo };
    private sealed record DeleteProductRequest(int ProductId);

    public string Type => MessageTypes.DeleteProduct;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var req = request.GetData<DeleteProductRequest>()
                  ?? throw new AppException(ErrorCodes.BadRequest, "Thiếu mã sản phẩm cần xóa.");

        if (req.ProductId <= 0)
            throw new AppException(ErrorCodes.BadRequest, "Mã sản phẩm không hợp lệ.");

        await using var conn = await Db.OpenAsync();

        try
        {
            await using var cmd = new SqlCommand("DELETE FROM dbo.SanPham WHERE MaSP = @id", conn)
                .With("@id", SqlDbType.Int, req.ProductId);

            int affected = await cmd.ExecuteNonQueryAsync();
            if (affected == 0)
                throw new AppException(ErrorCodes.BadRequest, $"Không tìm thấy sản phẩm mã {req.ProductId}.");

            return Message.Create(
               "PRODUCT_DELETED",
                new { productId = req.ProductId, softDeleted = false },
                request.RequestId);
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            await using var softCmd = new SqlCommand(
                "UPDATE dbo.SanPham SET NgungBan = 1 WHERE MaSP = @id", conn)
                .With("@id", SqlDbType.Int, req.ProductId);

            int updated = await softCmd.ExecuteNonQueryAsync();
            if (updated == 0)
                throw new AppException(ErrorCodes.BadRequest, $"Không tìm thấy sản phẩm mã {req.ProductId}.");

            return Message.Create(
                "PRODUCT_DELETED",
                new { productId = req.ProductId, softDeleted = true },
                request.RequestId);
        }
    }
}