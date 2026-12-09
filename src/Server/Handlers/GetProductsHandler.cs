using Common;
using Microsoft.Data.SqlClient;
using Server.Data;
using Server.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Server.Handlers
{
    /// <summary>
    /// GET_PRODUCTS
    ///   data = { includeInactive?: bool, lowStockOnly?: bool, keyword?: string } (tùy chọn)
    ///   -> GET_PRODUCTS_OK: data = { items: [ { productId, barcode, name, unit, importPrice, price, stock, minStock, isDiscontinued } ] }
    /// </summary>
    public sealed class GetProductsHandler : IMessageHandler
    {
        private sealed record GetProductsRequest(
            bool IncludeInactive = false,
            bool LowStockOnly = false,
            string? Keyword = null);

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

        public string Type => MessageTypes.GetProducts;

        public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
        {
            var req = request.GetData<GetProductsRequest>() ?? new GetProductsRequest();

            const string sql = """
            SELECT MaSP, MaVach, TenSP, DonViTinh, GiaNhap, GiaBan, TonKho, TonToiThieu, NgungBan
            FROM dbo.SanPham
            WHERE (@includeInactive = 1 OR NgungBan = 0)
              AND (@lowStockOnly = 0 OR TonKho <= TonToiThieu)
              AND (@keyword IS NULL OR @keyword = ''
                   OR TenSP LIKE @kw
                   OR MaVach LIKE @kw)
            ORDER BY MaSP ASC
            """;

            string? keyword = string.IsNullOrWhiteSpace(req.Keyword) ? null : req.Keyword.Trim();
            var items = new List<ProductDto>();

            await using var conn = await Db.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn)
                .With("@includeInactive", SqlDbType.Bit, req.IncludeInactive ? 1 : 0)
                .With("@lowStockOnly", SqlDbType.Bit, req.LowStockOnly ? 1 : 0)
                .With("@keyword", SqlDbType.NVarChar, (object?)keyword ?? DBNull.Value)
                .With("@kw", SqlDbType.NVarChar, keyword is null ? "%" : $"%{keyword}%");

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                items.Add(new ProductDto(
                    ProductId: reader.GetInt32(0),
                    Barcode: reader.IsDBNull(1) ? null : reader.GetString(1),
                    Name: reader.GetString(2),
                    Unit: reader.GetString(3),
                    ImportPrice: reader.GetDecimal(4),
                    Price: reader.GetDecimal(5),
                    Stock: reader.GetInt32(6),
                    MinStock: reader.GetInt32(7),
                    IsDiscontinued: reader.GetBoolean(8)
                ));
            }

            // Nếu MessageTypes của Common đã có hằng số GetProductsOk thì dùng MessageTypes.GetProductsOk
            return Message.Create("GET_PRODUCTS_OK", new { items }, request.RequestId);
        }
    }
}
