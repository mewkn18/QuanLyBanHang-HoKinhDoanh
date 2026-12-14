using System.Data;
using Common;
using Microsoft.Data.SqlClient;
using Server.Data;
using Server.Services;

namespace Server.Handlers;

// =====================================================================================
// KẾT CA (giữa ngày / cuối ngày) - thêm mới, không đổi giao thức có sẵn.
//   GET_SHIFT_SUMMARY {}  -> SHIFT_SUMMARY { from, to, cashier, orderCount, revenue, cash, transfer, debt, openingCash, expectedCash }
//   CLOSE_SHIFT { type: "MID" | "END", openingCash, countedCash, note }
//                         -> SHIFT_CLOSED  { shiftId, type, ...như trên..., countedCash, difference }
//   GET_SHIFTS { from, to } (Chủ hộ) -> SHIFT_LIST { items: [ ... ] }
// Ca bắt đầu từ lần kết ca gần nhất HÔM NAY của nhân viên đó (không có thì từ 00:00).
// Tiền mặt  = số tiền thực thu (DaTra) của đơn tiền mặt + phần trả trước của đơn ghi nợ.
// Tiền két dự kiến = tiền đầu ca + tiền mặt trong ca.
// Số liệu luôn tính lại trên server (không tin số client gửi lên).
// =====================================================================================

internal static class ShiftService
{
    public sealed record Summary(DateTime From, DateTime To, string Cashier, int OrderCount, decimal Revenue,
        decimal Cash, decimal Transfer, decimal Debt, decimal OpeningCash)
    {
        public decimal ExpectedCash => OpeningCash + Cash;
    }

    public static async Task<Summary> ComputeAsync(SqlConnection conn, SqlTransaction? tx, int userId, string cashier, decimal? openingCash)
    {
        DateTime now = DateTime.Now;
        DateTime from = DateTime.Today;
        decimal suggestedOpening = 0;

        // Lần kết ca gần nhất hôm nay: ca mới bắt đầu sau đó; nếu đó là kết ca GIỮA NGÀY thì tiền két chuyển sang ca sau.
        await using (var last = new SqlCommand(
            "SELECT TOP (1) KetThuc, LoaiCa, TienKetThucTe FROM dbo.KetCa WHERE MaNV = @nv AND KetThuc >= @d ORDER BY KetThuc DESC", conn, tx)
            .With("@nv", SqlDbType.Int, userId).With("@d", SqlDbType.DateTime2, DateTime.Today))
        await using (var r = await last.ExecuteReaderAsync())
        {
            if (await r.ReadAsync())
            {
                from = r.GetDateTime(0);
                if (r.GetString(1) == "GIUA_NGAY") suggestedOpening = r.GetDecimal(2);
            }
        }

        await using var cmd = new SqlCommand(
            "SELECT COUNT(*), ISNULL(SUM(TongTien),0), " +
            "ISNULL(SUM(CASE WHEN PhuongThuc <> 'TRANSFER' THEN DaTra ELSE 0 END),0), " +
            "ISNULL(SUM(CASE WHEN PhuongThuc = 'TRANSFER' THEN TongTien ELSE 0 END),0), " +
            "ISNULL(SUM(ConNo),0) " +
            "FROM dbo.HoaDon WHERE MaNV = @nv AND NgayLap > @f AND NgayLap <= @t", conn, tx)
            .With("@nv", SqlDbType.Int, userId)
            .With("@f", SqlDbType.DateTime2, from)
            .With("@t", SqlDbType.DateTime2, now);
        await using var rd = await cmd.ExecuteReaderAsync();
        await rd.ReadAsync();
        return new Summary(from, now, cashier, rd.GetInt32(0), rd.GetDecimal(1), rd.GetDecimal(2), rd.GetDecimal(3),
            rd.GetDecimal(4), openingCash ?? suggestedOpening);
    }

    public static object ToDto(Summary s) => new
    {
        from = s.From, to = s.To, cashier = s.Cashier, orderCount = s.OrderCount, revenue = s.Revenue,
        cash = s.Cash, transfer = s.Transfer, debt = s.Debt, openingCash = s.OpeningCash, expectedCash = s.ExpectedCash,
    };
}

public sealed class GetShiftSummaryHandler : IMessageHandler
{
    public string Type => MessageTypes.GetShiftSummary;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        await using var conn = await Db.OpenAsync();
        var s = await ShiftService.ComputeAsync(conn, null, session.UserId, session.FullName ?? session.Username ?? "", null);
        return Message.Create(MessageTypes.ShiftSummary, ShiftService.ToDto(s));
    }
}

public sealed class CloseShiftHandler : IMessageHandler
{
    private sealed record Req(string? Type, decimal? OpeningCash, decimal? CountedCash, string? Note);
    public string Type => MessageTypes.CloseShift;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var req = HandlerHelper.Need<Req>(request);
        string type = (req.Type ?? "").ToUpperInvariant() switch
        {
            "MID" => "GIUA_NGAY",
            "END" => "CUOI_NGAY",
            _ => throw new AppException(ErrorCodes.BadRequest, "Loại kết ca phải là MID (giữa ngày) hoặc END (cuối ngày)."),
        };
        decimal opening = Math.Max(0, req.OpeningCash ?? 0);
        decimal counted = req.CountedCash ?? throw new AppException(ErrorCodes.BadRequest, "Nhập số tiền đếm thực tế trong két.");
        if (counted < 0) throw new AppException(ErrorCodes.BadRequest, "Tiền đếm thực tế không được âm.");
        string? note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim()[..Math.Min(req.Note.Trim().Length, 200)];

        await using var conn = await Db.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.Serializable);
        var s = await ShiftService.ComputeAsync(conn, tx, session.UserId, session.FullName ?? session.Username ?? "", opening);

        int shiftId;
        await using (var ins = new SqlCommand(
            "INSERT dbo.KetCa(MaNV, LoaiCa, BatDau, KetThuc, SoDon, DoanhThu, TienMat, ChuyenKhoan, GhiNo, TienDauCa, TienKetDuKien, TienKetThucTe, GhiChu) " +
            "OUTPUT INSERTED.MaCa VALUES (@nv, @loai, @bd, @kt, @sd, @dt, @tm, @ck, @gn, @dc, @dk, @tt, @gc)", conn, tx)
            .With("@nv", SqlDbType.Int, session.UserId).With("@loai", SqlDbType.VarChar, type, 10)
            .With("@bd", SqlDbType.DateTime2, s.From).With("@kt", SqlDbType.DateTime2, s.To)
            .With("@sd", SqlDbType.Int, s.OrderCount).With("@dt", SqlDbType.Decimal, s.Revenue)
            .With("@tm", SqlDbType.Decimal, s.Cash).With("@ck", SqlDbType.Decimal, s.Transfer)
            .With("@gn", SqlDbType.Decimal, s.Debt).With("@dc", SqlDbType.Decimal, s.OpeningCash)
            .With("@dk", SqlDbType.Decimal, s.ExpectedCash).With("@tt", SqlDbType.Decimal, counted)
            .With("@gc", SqlDbType.NVarChar, note, 200))
        {
            shiftId = (int)(await ins.ExecuteScalarAsync())!;
        }
        await tx.CommitAsync();
        Console.WriteLine($"[shift] {session.Username} kết ca {type} #{shiftId}: {s.OrderCount} đơn, tiền két {counted:N0} (dự kiến {s.ExpectedCash:N0})");

        return Message.Create(MessageTypes.ShiftClosed, new
        {
            shiftId, type = type == "GIUA_NGAY" ? "MID" : "END",
            from = s.From, to = s.To, cashier = s.Cashier, orderCount = s.OrderCount, revenue = s.Revenue,
            cash = s.Cash, transfer = s.Transfer, debt = s.Debt, openingCash = s.OpeningCash, expectedCash = s.ExpectedCash,
            countedCash = counted, difference = counted - s.ExpectedCash, note,
        });
    }
}

public sealed class GetShiftsHandler : IMessageHandler
{
    public string Type => MessageTypes.GetShifts;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var (from, to) = (HandlerHelper.Opt<DateRange>(request) ?? new DateRange(null, null)).Resolve();
        var items = new List<object>();
        await using var conn = await Db.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT k.MaCa, k.LoaiCa, k.BatDau, k.KetThuc, nv.HoTen, k.SoDon, k.DoanhThu, k.TienMat, k.ChuyenKhoan, k.GhiNo, " +
            "       k.TienDauCa, k.TienKetDuKien, k.TienKetThucTe, k.ChenhLech, k.GhiChu " +
            "FROM dbo.KetCa k JOIN dbo.NhanVien nv ON nv.MaNV = k.MaNV " +
            "WHERE k.KetThuc >= @f AND k.KetThuc < @t ORDER BY k.KetThuc DESC", conn)
            .With("@f", SqlDbType.DateTime2, from).With("@t", SqlDbType.DateTime2, to);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            items.Add(new
            {
                shiftId = r.GetInt32(0), type = r.GetString(1) == "GIUA_NGAY" ? "MID" : "END",
                from = r.GetDateTime(2), to = r.GetDateTime(3), cashier = r.GetString(4), orderCount = r.GetInt32(5),
                revenue = r.GetDecimal(6), cash = r.GetDecimal(7), transfer = r.GetDecimal(8), debt = r.GetDecimal(9),
                openingCash = r.GetDecimal(10), expectedCash = r.GetDecimal(11), countedCash = r.GetDecimal(12),
                difference = r.GetDecimal(13), note = r.IsDBNull(14) ? null : r.GetString(14),
            });
        return Message.Create(MessageTypes.ShiftList, new { items });
    }
}
