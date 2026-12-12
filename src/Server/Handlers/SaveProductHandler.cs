using System.Data;
using Common;
using Microsoft.Data.SqlClient;
using Server.Data;
using Server.Services;

namespace Server.Handlers;

/// <summary>
/// SAVE_PRODUCT
///   data = { productId?: int, barcode?: string, name: string, unit: string,
///            importPrice: decimal, price: decimal, stock?: int, minStock?: int, isDiscontinued?: bool }
///   -> PRODUCT_SAVED: data = { productId, barcode, name, unit, importPrice, price, stock, minStock, isDiscontinued }
/// </summary>
public sealed class SaveProductHandler : IMessageHandler
{
    public string[]? AllowedRoles => new[] { Roles.ChuHo };
    private sealed record SaveProductRequest(
        int? ProductId,
        string? Barcode,
        string? Name,
        string? Unit,
        decimal ImportPrice,
        decimal Price,
        int? Stock,
        int? MinStock,
        bool IsDiscontinued = false);

    private sealed record ProductDto(
        int ProductId,
        string? Barcode,
        string Name,
        string Unit,
        decimal ImportPrice,
        decimal Price,
        int Stock,
        int MinStock,
        bool IsDiscontinued);

    public string Type => MessageTypes.SaveProduct;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var req = request.GetData<SaveProductRequest>()
                  ?? throw new AppException(ErrorCodes.BadRequest, "Thiếu dữ liệu sản phẩm.");

        string name = (req.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new AppException(ErrorCodes.BadRequest, "Tên sản phẩm không được để trống.");

        string unit = string.IsNullOrWhiteSpace(req.Unit) ? "Cái" : req.Unit.Trim();
        string? barcode = string.IsNullOrWhiteSpace(req.Barcode) ? null : req.Barcode.Trim();

        if (req.Price < 0 || req.ImportPrice < 0)
            throw new AppException(ErrorCodes.BadRequest, "Giá bán và giá nhập không được âm.");

        int minStock = Math.Max(0, req.MinStock ?? 0);
        int stock = Math.Max(0, req.Stock ?? 0);
        bool isDiscontinued = req.IsDiscontinued;

        await using var conn = await Db.OpenAsync();
        try
        {
            if ((req.ProductId ?? 0) <= 0)
            {
                const string insertSql = """
                    INSERT INTO dbo.SanPham (MaVach, TenSP, DonViTinh, GiaNhap, GiaBan, TonKho, TonToiThieu, NgungBan)
                    OUTPUT INSERTED.MaSP, INSERTED.MaVach, INSERTED.TenSP, INSERTED.DonViTinh,
                           INSERTED.GiaNhap, INSERTED.GiaBan, INSERTED.TonKho, INSERTED.TonToiThieu, INSERTED.NgungBan
                    VALUES (@barcode, @name, @unit, @importPrice, @price, @stock, @minStock, @isDiscontinued)
                    """;

                await using var cmd = new SqlCommand(insertSql, conn)
                    .With("@barcode", SqlDbType.NVarChar, (object?)barcode ?? DBNull.Value, 50)
                    .With("@name", SqlDbType.NVarChar, name, 200)
                    .With("@unit", SqlDbType.NVarChar, unit, 50)
                    .With("@importPrice", SqlDbType.Decimal, req.ImportPrice)
                    .With("@price", SqlDbType.Decimal, req.Price)
                    .With("@stock", SqlDbType.Int, stock)
                    .With("@minStock", SqlDbType.Int, minStock)
                    .With("@isDiscontinued", SqlDbType.Bit, isDiscontinued ? 1 : 0);

                await using var r = await cmd.ExecuteReaderAsync();
                if (!await r.ReadAsync())
                    throw new AppException(ErrorCodes.Internal, "Không thể tạo sản phẩm mới.");

                var dto = MapProduct(r);
                return Message.Create("PRODUCT_SAVED", dto, request.RequestId);
            }
            else
            {
                int id = req.ProductId!.Value;
                const string updateSql = """
                    UPDATE dbo.SanPham
                    SET MaVach = @barcode,
                        TenSP = @name,
                        DonViTinh = @unit,
                        GiaNhap = @importPrice,
                        GiaBan = @price,
                        TonKho = @stock,
                        TonToiThieu = @minStock,
                        NgungBan = @isDiscontinued
                    OUTPUT INSERTED.MaSP, INSERTED.MaVach, INSERTED.TenSP, INSERTED.DonViTinh,
                           INSERTED.GiaNhap, INSERTED.GiaBan, INSERTED.TonKho, INSERTED.TonToiThieu, INSERTED.NgungBan
                    WHERE MaSP = @id
                    """;

                await using var cmd = new SqlCommand(updateSql, conn)
                    .With("@id", SqlDbType.Int, id)
                    .With("@barcode", SqlDbType.NVarChar, (object?)barcode ?? DBNull.Value, 50)
                    .With("@name", SqlDbType.NVarChar, name, 200)
                    .With("@unit", SqlDbType.NVarChar, unit, 50)
                    .With("@importPrice", SqlDbType.Decimal, req.ImportPrice)
                    .With("@price", SqlDbType.Decimal, req.Price)
                    .With("@stock", SqlDbType.Int, stock)
                    .With("@minStock", SqlDbType.Int, minStock)
                    .With("@isDiscontinued", SqlDbType.Bit, isDiscontinued ? 1 : 0);

                await using var r = await cmd.ExecuteReaderAsync();
                if (!await r.ReadAsync())
                    throw new AppException(ErrorCodes.BadRequest, $"Không tìm thấy sản phẩm mã {id}.");

                var dto = MapProduct(r);
                return Message.Create("PRODUCT_SAVED", dto, request.RequestId);
            }
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            throw new AppException(ErrorCodes.BadRequest, "Mã vạch hoặc thông tin sản phẩm bị trùng.");
        }
    }

    private static ProductDto MapProduct(SqlDataReader r) => new(
        ProductId: r.GetInt32(0),
        Barcode: r.IsDBNull(1) ? null : r.GetString(1),
        Name: r.GetString(2),
        Unit: r.GetString(3),
        ImportPrice: r.GetDecimal(4),
        Price: r.GetDecimal(5),
        Stock: r.GetInt32(6),
        MinStock: r.GetInt32(7),
        IsDiscontinued: r.GetBoolean(8)
    );
}