using Defra.TradeImports.Messaging.Consuming;
using Infrastructure;
using Infrastructure.Messaging;
using Infrastructure.Messaging.Publishing;
using Microsoft.Extensions.Options;
using Trade.Gateway.Api.Contract.Events;
using TradeGatewayPublisher.Config;

namespace TradeGatewayPublisher.Features.IntraChanges
{
    public class AsbIntraUpdateConsumer(
        IAsbPublisher awsPublisher,
        IOptions<TracesServiceBusOptions> options,
        ILogger<AsbIntraUpdateConsumer> logger,
        IOptions<TracesUpdateConsumerOptions> consumerOptions
    ) : IMessageConsumer
    {
        public async Task ConsumeAsync(MessageContext context, CancellationToken cancellationToken = default)
        {
            var eventId = context.Body.FromJson<EventEnvelope<object>>()?.EventId;

            var publishKeys = consumerOptions
                .Value.IntraAsbPublishOptions.Where(intraAsbPublishOption =>
                    intraAsbPublishOption.QueueUrlForAsb == context.QueueUrl
                )
                .Select(intraAsbPublishOption => intraAsbPublishOption.PublishKey);

            var publishTopics = options.Value.IntraTopics.Where(intraTopic =>
                publishKeys.Contains(intraTopic.PublishKey)
            );

            foreach (var publishTopic in publishTopics)
            {
                logger.LogInformation(
                    "Publishing INTRA event {Id} to ASB topic {Topic}",
                    eventId,
                    publishTopic.TopicName
                );

                // Placeholder deduplication id — see "Message Deduplication" in README.md
                await awsPublisher.PublishAsync(
                    publishTopic.TopicName,
                    messageId: context.MessageId,
                    context.Headers.ToDictionary(header => header.Key, header => header.Value.StringValue),
                    context.Body,
                    publishTopic.MessageTtl,
                    cancellationToken: cancellationToken
                );

                logger.LogInformation(
                    "Published INTRA event id {Id} to ASB topic {Topic}",
                    eventId,
                    publishTopic.TopicName
                );
            }
        }
    }
}
