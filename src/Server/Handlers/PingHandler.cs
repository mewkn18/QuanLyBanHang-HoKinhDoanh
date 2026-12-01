using Common;

namespace Server.Handlers;

public sealed class PingHandler : IMessageHandler
{
    public string Type => MessageTypes.Ping;
    public bool RequiresAuth => false;

    public Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
        => Task.FromResult<Message?>(Message.Create(MessageTypes.Pong));
}
