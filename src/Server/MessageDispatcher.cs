using System.Reflection;
using Common;

namespace Server;

/// <summary>Nhận một message, kiểm tra đăng nhập và quyền, rồi chuyển cho handler tương ứng theo "type".</summary>
public sealed class MessageDispatcher
{
    private readonly Dictionary<string, IMessageHandler> _handlers;
    private readonly ServerContext _ctx;

    public MessageDispatcher(ServerContext ctx)
    {
        _ctx = ctx;
        // Tự tìm mọi lớp implement IMessageHandler trong project này.
        _handlers = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => typeof(IMessageHandler).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
            .Select(t => (IMessageHandler)Activator.CreateInstance(t)!)
            .ToDictionary(h => h.Type);

        foreach (var type in _handlers.Keys.OrderBy(x => x))
            Console.WriteLine($"[dispatcher] đăng ký handler: {type}");
    }

    public async Task<Message?> DispatchAsync(ClientSession session, Message request)
    {
        if (!_handlers.TryGetValue(request.Type, out var handler))
            return Message.Error(ErrorCodes.UnknownType, $"Không hỗ trợ message '{request.Type}'", request.RequestId);

        if (handler.RequiresAuth)
        {
            if (!session.IsLoggedIn || request.Token != session.Token)
                return Message.Error(ErrorCodes.NotLoggedIn, "Chưa đăng nhập hoặc token không hợp lệ", request.RequestId);

            if (handler.AllowedRoles is { } roles && !roles.Contains(session.Role))
                return Message.Error(ErrorCodes.Forbidden, "Vai trò hiện tại không được dùng chức năng này", request.RequestId);
        }

        try
        {
            var response = await handler.HandleAsync(session, request, _ctx);
            if (response != null) response.RequestId = request.RequestId;   // client ghép phản hồi theo requestId
            return response;
        }
        catch (Server.Services.AppException ex)
        {
            // Lỗi nghiệp vụ (sai mật khẩu, hết hàng...): trả nguyên mã lỗi cho client hiển thị.
            return Message.Error(ex.Code, ex.Message, request.RequestId);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[dispatcher] lỗi khi xử lý {request.Type}: {ex}");
            return Message.Error(ErrorCodes.Internal, "Lỗi xử lý trên máy chủ", request.RequestId);
        }
    }
}
