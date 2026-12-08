using Common;
using Server.Services;

namespace Server.Handlers;

public sealed class LogoutHandler : IMessageHandler
{
    public string Type => MessageTypes.Logout;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        Console.WriteLine($"[logout] {session.Username}");
        try
        {
            var user = new UserInfo(session.UserId, session.Username ?? "", session.FullName ?? "", session.Role ?? "", true);
            await AuthService.LogoutAsync(user, session.Endpoint.Split(':')[0]);
        }
        catch (Exception ex)
        {
            // Ghi nhật ký đăng xuất hỏng thì vẫn cho đăng xuất.
            Console.WriteLine($"[logout] không ghi được nhật ký: {ex.Message}");
        }
        session.SetLoggedOut();
        return null;
    }
}
