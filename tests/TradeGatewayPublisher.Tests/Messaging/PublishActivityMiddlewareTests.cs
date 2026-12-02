using AwesomeAssertions;
using Defra.TradeImports.Messaging.Publishing;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TradeGatewayPublisher.Messaging;

namespace TradeGatewayPublisher.Tests.Messaging;

public class PublishActivityMiddlewareTests
{
    private const string TopicArn =
        "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_ched_stream_internal.fifo";

    private const string TopicName = "trade_gateway_publisher_ched_stream_internal";
    private const string AsbTopicName = "trade-gateway-publisher-ched";

    private readonly IPublishActivityStore _store = Substitute.For<IPublishActivityStore>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task InvokeAsync_SnsTopic_RecordsTheTopicNameWithoutTheArnOrFifo()
    {
        await CreateSut().InvokeAsync(Context(TopicArn), () => Task.CompletedTask, Ct);

        await _store
            .Received(1)
            .RecordPublishedAsync(
                PublishTransport.Sns,
                TopicName,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_AsbTopic_RecordsItAsAsb()
    {
        await CreateSut().InvokeAsync(Context(AsbTopicName), () => Task.CompletedTask, Ct);

        await _store
            .Received(1)
            .RecordPublishedAsync(
                PublishTransport.Asb,
                AsbTopicName,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_PublishFails_RecordsTheFailureAndRethrows()
    {
        var act = () =>
            CreateSut()
                .InvokeAsync(
                    Context(TopicArn),
                    () => Task.FromException(new InvalidOperationException("publish failed")),
                    Ct
                );

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("publish failed");
        await _store
            .Received(1)
            .RecordFailedAsync(
                PublishTransport.Sns,
                TopicName,
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>()
            );
        await _store
            .DidNotReceive()
            .RecordPublishedAsync(
                Arg.Any<PublishTransport>(),
                Arg.Any<string>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_RecordingFails_ThePublishStillSucceeds()
    {
        _store
            .RecordPublishedAsync(
                Arg.Any<PublishTransport>(),
                Arg.Any<string>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>()
            )
            .ThrowsAsync(new InvalidOperationException("mongo is down"));

        var act = () => CreateSut().InvokeAsync(Context(TopicArn), () => Task.CompletedTask, Ct);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task InvokeAsync_RecordingTheFailureFails_TheOriginalPublishExceptionIsRethrown()
    {
        _store
            .RecordFailedAsync(
                Arg.Any<PublishTransport>(),
                Arg.Any<string>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>()
            )
            .ThrowsAsync(new InvalidOperationException("mongo is down"));

        var act = () =>
            CreateSut()
                .InvokeAsync(
                    Context(TopicArn),
                    () => Task.FromException(new InvalidOperationException("publish failed")),
                    Ct
                );

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("publish failed");
    }

    private PublishActivityMiddleware CreateSut() => new(_store, NullLogger<PublishActivityMiddleware>.Instance);

    private static PublishContext Context(string topicName) =>
        new()
        {
            TopicName = topicName,
            MessageBody = "{}",
            Headers = [],
        };
}
