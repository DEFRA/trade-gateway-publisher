using System.Text.Json;
using Defra.TradeImports.Messaging.Consuming;
using Defra.TradeImports.Messaging.Publishing;
using Infrastructure;
using Microsoft.Extensions.Options;
using Trade.Gateway.Api.Client.Clients;
using Trade.Gateway.Api.Contract.Certificate;
using TradeGatewayPublisher.Config;

namespace TradeGatewayPublisher.Features.DocomChanges;

public class DocomUpdateConsumer(
    ITracesGatewayDocomClient tracesGateway,
    ISnsPublisher snsPublisher,
    IOptions<TracesUpdatePublisherOptions> options,
    ILogger<DocomUpdateConsumer> logger
) : IMessageConsumer
{
    public async Task ConsumeAsync(MessageContext context, CancellationToken cancellationToken = default)
    {
        var message = JsonSerializer.Deserialize<DefraUNVTDDOCOMSummaryProfileItem>(context.Body);

        var apiResponse = await tracesGateway.GetDocomCertification(message!.Id, cancellationToken);
        await apiResponse.EnsureSuccessfulAsync();
        var certificate = apiResponse.Content;
        var @event = certificate!.ToEventEnvelope(context.GetTraceId());

        // Placeholder deduplication id — see "Message Deduplication" in README.md
        await snsPublisher.PublishAsync(
            options.Value.DocomTopicArn,
            JsonSerializer.Serialize(@event),
            duplicationId: message.GetDuplicationId(),
            cancellationToken: cancellationToken
        );
        logger.LogInformation(
            "Published DOCOM event {Id} to SNS ARN {Topic}",
            @event.EventId,
            options.Value.DocomTopicArn
        );
    }
}
