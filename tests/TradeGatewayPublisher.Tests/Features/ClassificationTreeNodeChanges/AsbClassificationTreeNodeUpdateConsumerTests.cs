using System.Text.Json;
using Amazon.SQS.Model;
using AwesomeAssertions;
using Defra.TradeImports.Messaging.Consuming;
using Infrastructure.Messaging.Publishing;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Trade.Gateway.Api.Contract.Events;
using TradeGatewayPublisher.Features.ClassificationTreeNodeChanges;

namespace TradeGatewayPublisher.Tests.Features.ClassificationTreeNodeChanges;

public class AsbClassificationTreeNodeUpdateConsumerTests
{
    private readonly IAsbPublisher _asbPublisher = Substitute.For<IAsbPublisher>();
    private readonly ILogger<AsbClassificationTreeNodeUpdateConsumer> _logger = Substitute.For<
        ILogger<AsbClassificationTreeNodeUpdateConsumer>
    >();

    private const string TestEventId = "00000000-0000-0000-0000-111111111111";
    private readonly AsbClassificationTreeNodeUpdateConsumer _sut;

    public AsbClassificationTreeNodeUpdateConsumerTests()
    {
        var options = TestTracesOptions.TracesServiceBusOptions();
        var consumerOptions = TestTracesOptions.TracesUpdateConsumerOptions;

        _sut = new AsbClassificationTreeNodeUpdateConsumer(_asbPublisher, options, _logger, consumerOptions);
    }

    [Fact]
    public async Task ConsumeAsync_should_publish_to_service_bus_with_expected_values()
    {
        // Arrange
        var ctx = CreateContext("msg-classification");
        _logger.IsEnabled(LogLevel.Information).Returns(true);

        // Act
        await _sut.ConsumeAsync(ctx, CancellationToken.None);

        // Assert
        await _asbPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<string>(topic => topic == "classificationtreenode-topic"),
                Arg.Is<string>(id => id == ctx.MessageId),
                Arg.Is<Dictionary<string, string>>(headers =>
                    headers.ContainsKey(ClassificationTreeMessageHeaderKeys.TreeId)
                    && headers[ClassificationTreeMessageHeaderKeys.TreeId] == "cheda"
                    && headers.ContainsKey(ClassificationTreeMessageHeaderKeys.DuplicationId)
                    && headers[ClassificationTreeMessageHeaderKeys.DuplicationId] == "node-1_1720000000000"
                ),
                Arg.Is<string>(body => body == ctx.Body),
                Arg.Is<double?>(ttl => ttl == null),
                Arg.Any<CancellationToken>()
            );

        var logCalls = _logger.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log)).ToList();

        logCalls.Count.Should().Be(2);

        var rendered = logCalls
            .Select(c =>
            {
                var args = c.GetArguments();
                var state = args[2];
                var exception = args[3] as Exception;
                var formatter = args[4];
                var invoke = formatter!.GetType().GetMethod("Invoke")!;
                return (string)invoke.Invoke(formatter, [state, exception])!;
            })
            .ToList();

        rendered.Should().Contain(m => m.Contains("Publishing Classification Tree Node event"));

        rendered.Should().Contain(m => m.Contains("Published Classification Tree Node event"));
    }

    [Fact]
    public async Task ConsumeAsync_should_publish_to_service_bus_with_message_ttl()
    {
        var options = TestTracesOptions.TracesServiceBusOptions(classificationTreeNodeMessageTtl: 1);
        var consumerOptions = TestTracesOptions.MultiTopicTracesUpdateConsumerOptions;

        var sut = new AsbClassificationTreeNodeUpdateConsumer(_asbPublisher, options, _logger, consumerOptions);

        var ctx = CreateContext("msg-classification", "internal-classification-stream-asb-queue-url-1");

        await sut.ConsumeAsync(ctx, CancellationToken.None);

        await _asbPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<string>(topic => topic == "classificationtreenode-topic"),
                Arg.Is<string>(id => id == ctx.MessageId),
                Arg.Is<Dictionary<string, string>>(headers =>
                    headers.ContainsKey(ClassificationTreeMessageHeaderKeys.TreeId)
                    && headers[ClassificationTreeMessageHeaderKeys.TreeId] == "cheda"
                    && headers.ContainsKey(ClassificationTreeMessageHeaderKeys.DuplicationId)
                    && headers[ClassificationTreeMessageHeaderKeys.DuplicationId] == "node-1_1720000000000"
                ),
                Arg.Is<string>(body => body == ctx.Body),
                Arg.Is<double?>(1),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ConsumeAsync_should_publish_to_corresponding_service_bus_with_same_publishkey()
    {
        var options = TestTracesOptions.MultiTopicTracesServiceBusOptions;
        var consumerOptions = TestTracesOptions.MultiTopicTracesUpdateConsumerOptions;

        var ctx1 = CreateContext("msg-1", "internal-classification-stream-asb-queue-url-1");
        var ctx2 = CreateContext("msg-2", "internal-classification-stream-asb-queue-url-2");

        var consumer1 = new AsbClassificationTreeNodeUpdateConsumer(_asbPublisher, options, _logger, consumerOptions);
        var consumer2 = new AsbClassificationTreeNodeUpdateConsumer(_asbPublisher, options, _logger, consumerOptions);

        await consumer1.ConsumeAsync(ctx1, CancellationToken.None);
        await consumer2.ConsumeAsync(ctx2, CancellationToken.None);

        await _asbPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<string>(q => q == "classificationtreenode-topic-1"),
                Arg.Is<string>(id => id == ctx1.MessageId),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Is<string>(body => body == ctx1.Body),
                Arg.Is<double?>(ttl => ttl == null),
                Arg.Any<CancellationToken>()
            );

        await _asbPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<string>(q => q == "classificationtreenode-topic-2"),
                Arg.Is<string>(id => id == ctx2.MessageId),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Is<string>(body => body == ctx2.Body),
                Arg.Is<double?>(ttl => ttl == null),
                Arg.Any<CancellationToken>()
            );
    }

    private static MessageContext CreateContext(
        string id,
        string queueUrl = "internal-classification-stream-asb-queue-url"
    )
    {
        var body = JsonSerializer.Serialize(
            new EventEnvelope<object>
            {
                EventId = Guid.Parse(TestEventId),
                AggregateId = "123",
                AggregateType = "aggType",
                EventType = "eventType",
                Data = """
                {"test":"data"}
                """,
                Metadata = new EventEnvelopeMetadata
                {
                    CorrelationId = "00000000-0000-0000-0000-222222222222",
                    SchemaUri = new Uri("http://uri"),
                    SchemaVersion = "1.0",
                },
                SubType = "subtype",
                Timestamp = new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc),
            }
        );

        return new MessageContext
        {
            Message = new Message
            {
                Body = body,
                MessageId = id,
                MessageAttributes = new Dictionary<string, MessageAttributeValue>
                {
                    [ClassificationTreeMessageHeaderKeys.TreeId] = new() { DataType = "String", StringValue = "cheda" },
                    [ClassificationTreeMessageHeaderKeys.DuplicationId] = new()
                    {
                        DataType = "String",
                        StringValue = "node-1_1720000000000",
                    },
                },
            },
            Body = body,
            QueueUrl = queueUrl,
            ConsumerType = typeof(AsbClassificationTreeNodeUpdateConsumer),
        };
    }
}
