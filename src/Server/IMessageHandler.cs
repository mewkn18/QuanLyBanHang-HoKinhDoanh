using Common;

namespace Server;

/// <summary>
/// Mỗi loại message có một lớp xử lý riêng, đặt trong thư mục Handlers/.
/// Chỉ cần tạo lớp mới implement interface này, server tự tìm thấy (không phải sửa chỗ nào khác).
/// </summary>
public interface IMessageHandler
{
    /// <summary>Giá trị trường "type" của message mà lớp này xử lý (dùng hằng trong MessageTypes).</summary>
    string Type { get; }

    /// <summary>Có yêu cầu đã đăng nhập không. LOGIN và PING đặt false.</summary>
    bool RequiresAuth => true;

    /// <summary>Vai trò được phép gọi. null = mọi vai trò (dùng hằng trong Roles).</summary>
    string[]? AllowedRoles => null;

    /// <summary>Xử lý yêu cầu. Trả về message phản hồi, hoặc null nếu không cần phản hồi.</summary>
    Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx);
}
