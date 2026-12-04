using Defra.TradeImports.Messaging.Publishing;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Infrastructure.Messaging.Extensions;

namespace TradeGatewayPublisher.Messaging;

public sealed class PublishActivityMiddleware(IPublishActivityStore store, ILogger<PublishActivityMiddleware> logger)
    : IPublishMiddleware
{
    public async Task InvokeAsync(
        PublishContext context,
        Func<Task> next,
        CancellationToken cancellationToken = default
    )
    {
        var transport = GetTransportType(context.TopicName);
        var key = context.TopicName.ToTopicKey();

        try
        {
            await next();
        }
        catch (Exception)
        {
            await RecordAsync(store.RecordFailedAsync(transport, key, DateTimeOffset.UtcNow, CancellationToken.None));
            throw;
        }

        await RecordAsync(store.RecordPublishedAsync(transport, key, DateTimeOffset.UtcNow, cancellationToken));
    }

    private async Task RecordAsync(Task recording)
    {
        try
        {
            await recording;
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not record the publish activity");
        }
    }

    private static PublishTransport GetTransportType(string topicName) =>
        topicName.Contains(':') || topicName.EndsWith(".fifo") ? PublishTransport.Sns : PublishTransport.Asb;
}
