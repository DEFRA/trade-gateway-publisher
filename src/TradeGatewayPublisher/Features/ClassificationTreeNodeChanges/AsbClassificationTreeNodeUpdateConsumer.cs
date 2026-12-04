using Defra.TradeImports.Messaging.Consuming;
using Infrastructure;
using Infrastructure.Messaging;
using Infrastructure.Messaging.Publishing;
using Microsoft.Extensions.Options;
using Trade.Gateway.Api.Contract.Events;
using TradeGatewayPublisher.Config;

namespace TradeGatewayPublisher.Features.ClassificationTreeNodeChanges
{
    public partial class AsbClassificationTreeNodeUpdateConsumer(
        IAsbPublisher awsPublisher,
        IOptions<TracesServiceBusOptions> options,
        ILogger<AsbClassificationTreeNodeUpdateConsumer> logger,
        IOptions<TracesUpdateConsumerOptions> consumerOptions
    ) : IMessageConsumer
    {
        public async Task ConsumeAsync(MessageContext context, CancellationToken cancellationToken = default)
        {
            var eventId = context.Body.FromJson<EventEnvelope<object>>()?.EventId;

            var publishKeys = consumerOptions
                .Value.ClassificationTreeNodeAsbPublishOptions.Where(classificationTreeNodeAsbPublishOption =>
                    classificationTreeNodeAsbPublishOption.QueueUrlForAsb == context.QueueUrl
                )
                .Select(classificationTreeNodeAsbPublishOption => classificationTreeNodeAsbPublishOption.PublishKey);

            var publishTopics = options.Value.ClassificationTreeNodeTopics.Where(classificationTreeNodeTopic =>
                publishKeys.Contains(classificationTreeNodeTopic.PublishKey)
            );

            foreach (var publishTopic in publishTopics)
            {
                LogPublishingTreeNode(eventId, publishTopic.TopicName);

                await awsPublisher.PublishAsync(
                    publishTopic.TopicName,
                    messageId: context.MessageId,
                    context.Headers.ToDictionary(header => header.Key, header => header.Value.StringValue),
                    context.Body,
                    publishTopic.MessageTtl,
                    cancellationToken: cancellationToken
                );

                LogPublishedTreeNode(eventId, publishTopic.TopicName);
            }
        }

        [LoggerMessage(
            Level = LogLevel.Information,
            Message = "Publishing Classification Tree Node event {EventId} to ASB topic {AsbTopic}"
        )]
        private partial void LogPublishingTreeNode(Guid? eventId, string asbTopic);

        [LoggerMessage(
            Level = LogLevel.Information,
            Message = "Published Classification Tree Node event {EventId} to ASB topic {AsbTopic}"
        )]
        private partial void LogPublishedTreeNode(Guid? eventId, string asbTopic);
    }
}
