using Infrastructure.Messaging;
using Microsoft.Extensions.Options;
using TradeGatewayPublisher.Config;

namespace TradeGatewayPublisher.Tests
{
    internal static class TestTracesOptions
    {
        public static IOptions<TracesServiceBusOptions> TracesServiceBusOptions(
            double? intraMessageTtl = null,
            double? chedMessageTtl = null,
            double? classificationTreeNodeMessageTtl = null
        ) =>
            Options.Create(
                new TracesServiceBusOptions
                {
                    Intra = new ServiceBusTopic { TopicName = "intra-topic", MessageTtl = intraMessageTtl },
                    Ched = new ServiceBusTopic { TopicName = "ched-topic", MessageTtl = chedMessageTtl },
                    ClassificationTreeNode = new ServiceBusTopic
                    {
                        TopicName = "classificationtreenode-topic",
                        MessageTtl = classificationTreeNodeMessageTtl,
                    },
                    ConnectionString = "Endpoint=sb://127.0.0.1;",
                }
            );

        public static IOptions<TracesUpdatePublisherOptions> TracesUpdatePublisherOptions =>
            Options.Create(
                new TracesUpdatePublisherOptions
                {
                    IntraTopicArn = "test-intra-topic",
                    IntraInternalTopicArn = "test-intra-internal-topic",
                    ChedTopicArn = "test-ched-topic",
                    ChedInternalTopicArn = "test-ched-internal-topic",
                    DocomTopicArn = "test-docom-topic",
                    DocomInternalTopicArn = "test-docom-internal-topic",
                    ClassificationTreeNodeTopicArn = "test-classification-tree-node-topic",
                    ClassificationTreeNodeInternalTopicArn = "test-classification-tree-node-internal-topic",
                    ClassificationTreeIds = ["cheda", "chedp", "intra_trade"],
                    ReferenceDataCompressionThresholdBytes = 1024 * 768,
                }
            );
    }
}
