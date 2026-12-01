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
                    IntraTopics = new[]
                    {
                        new PublishTopic
                        {
                            PublishKey = "Test1",
                            TopicName = "intra-topic",
                            MessageTtl = intraMessageTtl,
                        },
                    },
                    ChedTopics = new[]
                    {
                        new PublishTopic
                        {
                            PublishKey = "Test1",
                            TopicName = "ched-topic",
                            MessageTtl = chedMessageTtl,
                        },
                    },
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
                    ClassificationTreeNodeTopicArn = "test-classification-tree-node-topic",
                    ClassificationTreeNodeInternalTopicArn = "test-classification-tree-node-internal-topic",
                    ClassificationTreeIds = ["cheda", "chedp", "intra_trade"],
                    ReferenceDataCompressionThresholdBytes = 1024 * 768,
                }
            );

        public static IOptions<TracesUpdateConsumerOptions> TracesUpdateConsumerOptions =>
            Options.Create(
                new TracesUpdateConsumerOptions
                {
                    IntraQueueUrl = "internal-intra-stream-queue-url",
                    IntraAsbPublishOptions = new[]
                    {
                        new AsbPublishOption
                        {
                            PublishKey = "Test1",
                            QueueUrlForAsb = "internal-intra-stream-asb-queue-url",
                        },
                    },
                    ChedQueueUrl = "internal-ched-stream-queue-url",
                    ChedAsbPublishOptions = new[]
                    {
                        new AsbPublishOption
                        {
                            PublishKey = "Test1",
                            QueueUrlForAsb = "internal-ched-stream-asb-queue-url",
                        },
                    },
                    ClassificationTreeNodeQueueUrl = "internal-classification-stream-queue-url",
                    ClassificationTreeNodeQueueUrlForAsb = "internal-classification-stream-asb-queue-url",
                }
            );

        public static IOptions<TracesServiceBusOptions> MultiTopicTracesServiceBusOptions =>
            Options.Create(
                new TracesServiceBusOptions
                {
                    IntraTopics = new[]
                    {
                        new PublishTopic { PublishKey = "Test1", TopicName = "intra-topic-1" },
                        new PublishTopic { PublishKey = "Test2", TopicName = "intra-topic-2" },
                    },
                    ChedTopics = new[]
                    {
                        new PublishTopic { PublishKey = "Test1", TopicName = "ched-topic-1" },
                        new PublishTopic { PublishKey = "Test2", TopicName = "ched-topic-2" },
                    },
                    ClassificationTreeNode = new ServiceBusTopic
                    {
                        TopicName = "classificationtreenode-topic",
                        MessageTtl = null,
                    },
                    ConnectionString = "Endpoint=sb://127.0.0.1;",
                }
            );

        public static IOptions<TracesUpdateConsumerOptions> MultiTopicTracesUpdateConsumerOptions =>
            Options.Create(
                new TracesUpdateConsumerOptions
                {
                    IntraQueueUrl = "internal-intra-stream-queue-url",
                    IntraAsbPublishOptions = new[]
                    {
                        new AsbPublishOption
                        {
                            PublishKey = "Test1",
                            QueueUrlForAsb = "internal-intra-stream-asb-queue-url-1",
                        },
                        new AsbPublishOption
                        {
                            PublishKey = "Test2",
                            QueueUrlForAsb = "internal-intra-stream-asb-queue-url-2",
                        },
                    },
                    ChedQueueUrl = "internal-ched-stream-queue-url",
                    ChedAsbPublishOptions = new[]
                    {
                        new AsbPublishOption
                        {
                            PublishKey = "Test1",
                            QueueUrlForAsb = "internal-ched-stream-asb-queue-url-1",
                        },
                        new AsbPublishOption
                        {
                            PublishKey = "Test2",
                            QueueUrlForAsb = "internal-ched-stream-asb-queue-url-2",
                        },
                    },
                    ClassificationTreeNodeQueueUrl = "internal-classification-stream-queue-url",
                    ClassificationTreeNodeQueueUrlForAsb = "internal-classification-stream-asb-queue-url",
                }
            );
    }
}
