using System.Text.Json;
using Common;
using Server.Services;

namespace Server.Handlers;

/// <summary>Hàm dùng chung cho các handler người dùng, báo cáo, khách hàng, công nợ.</summary>
internal static class HandlerHelper
{
    public static readonly string[] ChuHoOnly = { Roles.ChuHo };

    public static T Need<T>(Message req) where T : class
    {
        try { return req.GetData<T>() ?? throw new AppException(ErrorCodes.BadRequest, "Thiếu dữ liệu gửi lên."); }
        catch (JsonException) { throw new AppException(ErrorCodes.BadRequest, "Dữ liệu gửi lên sai định dạng."); }
    }

    public static T? Opt<T>(Message req) where T : class
    {
        try { return req.GetData<T>(); }
        catch (JsonException) { throw new AppException(ErrorCodes.BadRequest, "Dữ liệu gửi lên sai định dạng."); }
    }

    public static UserInfo Actor(ClientSession s)
        => new(s.UserId, s.Username ?? "", s.FullName ?? "", ToDbRole(s.Role), true);

    public static string ToDbRole(string? protocolRole) => protocolRole switch
    {
        Roles.ChuHo => "QUANLY",
        Roles.ThuNgan => "THUNGAN",
        _ => throw new AppException("INVALID_INPUT", "Vai trò không hợp lệ."),
    };
}