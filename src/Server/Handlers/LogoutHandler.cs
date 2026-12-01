using Common;

namespace Server.Handlers;

public sealed class LogoutHandler : IMessageHandler
{
    public string Type => MessageTypes.Logout;

    public Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        Console.WriteLine($"[logout] {session.Username}");
        session.SetLoggedOut();
        return Task.FromResult<Message?>(null);
    }
}
