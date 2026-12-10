using Common;
using Server.Services;

namespace Server.Handlers;

public record SaveUserPayload(int? Id, string? Username, string? FullName, string? Role, string? Password, bool Active);

public sealed class GetUsersHandler : IMessageHandler
{
    public string Type => MessageTypes.GetUsers;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var users = await UserService.GetUsersAsync();
        var items = users.Select(u => new
        {
            id = u.Id,
            username = u.Username,
            fullName = u.FullName,
            role = LoginHandler.ToProtocolRole(u.Role),
            active = u.Active,
        });
        return Message.Create(MessageTypes.UserList, new { items });
    }
}

public sealed class SaveUserHandler : IMessageHandler
{
    public string Type => MessageTypes.SaveUser;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var p = HandlerHelper.Need<SaveUserPayload>(request);
        int id = await UserService.SaveAsync(HandlerHelper.Actor(session),
            new SaveUserRequest(p.Id, p.Username ?? "", p.FullName ?? "", HandlerHelper.ToDbRole(p.Role), p.Password, p.Active));
        return Message.Create(MessageTypes.SaveUserOk, new { id });
    }
}