using Defra.TradeImports.Messaging.Publishing;
using Infrastructure;
using Microsoft.Extensions.Options;
using Trade.Gateway.Api.Client.Clients;
using Trade.Gateway.Api.Contract.Certificate;
using TradeGatewayPublisher.Config;

namespace TradeGatewayPublisher.Features.DocomChanges;

public sealed class TracesDocomChangesJob(
    ITracesGatewayDocomClient tracesGateway,
    ISnsPublisher snsPublisher,
    IOptions<TracesUpdatePublisherOptions> options,
    ILogger<TracesDocomChangesJob> logger
) : TracesChangesJobBase<DefraUNVTDDOCOMSummaryProfileItem>(snsPublisher, logger)
{
    public override string Name => "TracesDocomChangesJob";

    protected override string SourceTag => "DOCOM";

    protected override string GetTopicArn() => options.Value.DocomInternalTopicArn;

    protected override string GetId(DefraUNVTDDOCOMSummaryProfileItem item) => item.GetDuplicationId();

    protected override async Task<TracesChangesPage<DefraUNVTDDOCOMSummaryProfileItem>> FetchPageAsync(
        DateTimeOffset watermark,
        DateTimeOffset now,
        int pageSize,
        int offset,
        CancellationToken cancellationToken
    )
    {
        var updatesResponse = await tracesGateway.FindDocomUpdates(watermark, now, pageSize, offset, cancellationToken);

        await updatesResponse.EnsureSuccessfulAsync();

        var items = updatesResponse.Content?.Items ?? Enumerable.Empty<DefraUNVTDDOCOMSummaryProfileItem>();
        var hasMore = updatesResponse.Content is { HasMore: true };

        return new TracesChangesPage<DefraUNVTDDOCOMSummaryProfileItem>(items, hasMore);
    }
}
