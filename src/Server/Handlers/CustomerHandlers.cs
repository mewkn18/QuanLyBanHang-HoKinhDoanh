using Common;
using Server.Services;

namespace Server.Handlers;

public record KeywordPayload(string? Keyword);

public sealed class GetCustomersHandler : IMessageHandler
{
    public string Type => MessageTypes.GetCustomers;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var kw = HandlerHelper.Opt<KeywordPayload>(request)?.Keyword;
        return Message.Create(MessageTypes.CustomerList, new { items = await CustomerDebtService.GetCustomersAsync(kw) });
    }
}

public sealed class SaveCustomerHandler : IMessageHandler
{
    public string Type => MessageTypes.SaveCustomer;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        int id = await CustomerDebtService.SaveCustomerAsync(HandlerHelper.Need<SaveCustomerRequest>(request));
        return Message.Create(MessageTypes.SaveCustomerOk, new { id });
    }
}