using Common;
using Server.Services;

namespace Server.Handlers;

public record ReportPayload(DateOnly From, DateOnly To, int TopN);

public sealed class GetReportHandler : IMessageHandler
{
    public string Type => MessageTypes.GetReport;
    public string[]? AllowedRoles => HandlerHelper.ChuHoOnly;

    public async Task<Message?> HandleAsync(ClientSession session, Message request, ServerContext ctx)
    {
        var p = HandlerHelper.Need<ReportPayload>(request);
        var report = await ReportService.GetReportAsync(p.From, p.To, p.TopN);
        return Message.Create(MessageTypes.ReportData, report);
    }
}