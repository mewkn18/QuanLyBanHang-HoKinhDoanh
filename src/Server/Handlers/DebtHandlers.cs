using Common;
using Server.Services;

namespace Server.Handlers;

public record CustomerIdPayload(int CustomerId);
public record PayDebtPayload(int CustomerId, decimal Amount, string? Note);

public sealed class GetDebtsHandler : IMessageHandler
{
    public string Type => MessageTypes.GetDebts;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var kw = HandlerHelper.Opt<KeywordPayload>(request)?.Keyword;
        return Message.Create(MessageTypes.DebtList, new { items = await CustomerDebtService.GetDebtListAsync(kw) });
    }
}

public sealed class GetDebtDetailHandler : IMessageHandler
{
    public string Type => MessageTypes.GetDebtDetail;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var p = HandlerHelper.Need<CustomerIdPayload>(request);
        return Message.Create(MessageTypes.DebtDetail, await CustomerDebtService.GetDebtDetailAsync(p.CustomerId));
    }
}

public sealed class PayDebtHandler : IMessageHandler
{
    public string Type => MessageTypes.PayDebt;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var p = HandlerHelper.Need<PayDebtPayload>(request);
        decimal left = await CustomerDebtService.PayDebtAsync(HandlerHelper.Actor(session), p.CustomerId, p.Amount, p.Note);
        return Message.Create(MessageTypes.PayDebtOk, new { debt = left });
    }
}