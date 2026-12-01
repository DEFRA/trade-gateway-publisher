using System.Text.Json;
using Amazon.SQS.Model;
using Defra.TradeImports.Messaging.Consuming;
using Infrastructure.Messaging.Publishing;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Trade.Gateway.Api.Contract.Events;
using TradeGatewayPublisher.Features.ChedChanges;

namespace TradeGatewayPublisher.Tests.Features.ChedChanges;

public class AsbChedUpdateConsumerTests
{
    private readonly IAsbPublisher _asbPublisher = Substitute.For<IAsbPublisher>();
    private readonly ILogger<AsbChedUpdateConsumer> _logger = Substitute.For<ILogger<AsbChedUpdateConsumer>>();
    private readonly AsbChedUpdateConsumer _sut;
    private const string TestEventId = "00000000-0000-0000-0000-111111111111";

    public AsbChedUpdateConsumerTests()
    {
        var options = TestTracesOptions.TracesServiceBusOptions();
        var consumerOptions = TestTracesOptions.TracesUpdateConsumerOptions;

        _sut = new AsbChedUpdateConsumer(_asbPublisher, options, _logger, consumerOptions);
    }

    [Fact]
    public async Task ConsumeAsync_should_publish_to_service_bus_with_expected_values()
    {
        // Arrange
        var ctx = CreateContext("msg-ched");

        // Act
        await _sut.ConsumeAsync(ctx, CancellationToken.None);

        // Assert
        await _asbPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<string>(q => q == "ched-topic"),
                Arg.Is<string>(id => id == ctx.MessageId),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Is<string>(body => body == ctx.Body),
                Arg.Is<double?>(ttl => ttl == null),
                Arg.Any<CancellationToken>()
            );

        // Expect two log entries that include the TestEventId in their message/state
        _logger
            .Received(2)
            .Log(
                Arg.Any<LogLevel>(),
                Arg.Any<EventId>(),
                Arg.Is<object>(o => o.ToString()!.Contains(TestEventId)),
                Arg.Any<Exception>(),
                Arg.Any<Func<object, Exception?, string>>()
            );
    }

    [Fact]
    public async Task ConsumeAsync_should_publish_to_service_bus_with_message_ttl()
    {
        var options = TestTracesOptions.TracesServiceBusOptions(chedMessageTtl: 1);
        var consumerOptions = TestTracesOptions.MultiTopicTracesUpdateConsumerOptions;

        var sut = new AsbChedUpdateConsumer(_asbPublisher, options, _logger, consumerOptions);

        var ctx = CreateContext("msg-ched", "internal-ched-stream-asb-queue-url-1");

        await sut.ConsumeAsync(ctx, CancellationToken.None);

        await _asbPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<string>(q => q == "ched-topic"),
                Arg.Is<string>(id => id == ctx.MessageId),
                Arg.Any<Dictionary<string, string>>(),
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

        var ctx1 = CreateContext("msg-1", "internal-ched-stream-asb-queue-url-1");
        var ctx2 = CreateContext("msg-2", "internal-ched-stream-asb-queue-url-2");

        var consumer1 = new AsbChedUpdateConsumer(_asbPublisher, options, _logger, consumerOptions);
        var consumer2 = new AsbChedUpdateConsumer(_asbPublisher, options, _logger, consumerOptions);

        await consumer1.ConsumeAsync(ctx1, CancellationToken.None);
        await consumer2.ConsumeAsync(ctx2, CancellationToken.None);

        await _asbPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<string>(q => q == "ched-topic-1"),
                Arg.Is<string>(id => id == ctx1.MessageId),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Is<string>(body => body == ctx1.Body),
                Arg.Is<double?>(ttl => ttl == null),
                Arg.Any<CancellationToken>()
            );

        await _asbPublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<string>(q => q == "ched-topic-2"),
                Arg.Is<string>(id => id == ctx2.MessageId),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Is<string>(body => body == ctx2.Body),
                Arg.Is<double?>(ttl => ttl == null),
                Arg.Any<CancellationToken>()
            );
    }

    private static MessageContext CreateContext(string id, string queueUrl = "internal-ched-stream-asb-queue-url")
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
        return new MessageContext()
        {
            Message = new Message { Body = body, MessageId = id },
            Body = body,
            QueueUrl = queueUrl,
            ConsumerType = typeof(AsbChedUpdateConsumer),
        };
    }
}
