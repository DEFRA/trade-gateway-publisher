using Defra.TradeImports.Messaging.Consuming;
using Infrastructure;
using Infrastructure.Messaging;
using Infrastructure.Messaging.Publishing;
using Microsoft.Extensions.Options;
using Trade.Gateway.Api.Contract.Events;
using TradeGatewayPublisher.Config;

namespace TradeGatewayPublisher.Features.ChedChanges
{
    public class AsbChedUpdateConsumer(
        IAsbPublisher asbPublisher,
        IOptions<TracesServiceBusOptions> options,
        ILogger<AsbChedUpdateConsumer> logger,
        IOptions<TracesUpdateConsumerOptions> consumerOptions
    ) : IMessageConsumer
    {
        public async Task ConsumeAsync(MessageContext context, CancellationToken cancellationToken = default)
        {
            // only need the envelope here
            var eventId = context.Body.FromJson<EventEnvelope<object>>()?.EventId;

            var publishKeys = consumerOptions
                .Value.ChedAsbPublishOptions.Where(chedAsbPublishOption =>
                    chedAsbPublishOption.QueueUrlForAsb == context.QueueUrl
                )
                .Select(chedAsbPublishOption => chedAsbPublishOption.PublishKey);

            var publishTopics = options.Value.ChedTopics.Where(chedTopic => publishKeys.Contains(chedTopic.PublishKey));

            foreach (var publishTopic in publishTopics)
            {
                logger.LogInformation(
                    "Publishing CHED event {Id} to ASB topic {Topic}",
                    eventId,
                    publishTopic.TopicName
                );

                // Placeholder deduplication id — see "Message Deduplication" in README.md
                await asbPublisher.PublishAsync(
                    publishTopic.TopicName,
                    messageId: context.MessageId,
                    context.Headers.ToDictionary(header => header.Key, header => header.Value.StringValue),
                    context.Body,
                    publishTopic.MessageTtl,
                    cancellationToken: cancellationToken
                );

                logger.LogInformation(
                    "Published CHED event {Id} to ASB topic {Topic}",
                    eventId,
                    publishTopic.TopicName
                );
            }
        }
    }
}
