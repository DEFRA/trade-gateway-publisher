using System.Net;
using AwesomeAssertions;
using Defra.TradeImports.Messaging;
using Defra.TradeImports.Messaging.Publishing;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Infrastructure.Scheduler;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Refit;
using Trade.Gateway.Api.Client.Clients;
using Trade.Gateway.Api.Contract.Certificate;
using TradeGatewayPublisher.Config;
using TradeGatewayPublisher.Features.ChedChanges;

namespace TradeGatewayPublisher.Tests.Features.ChedChanges;

public class TracesChedChangesJobTests
{
    private readonly ITracesGatewayChedClient _gateway = Substitute.For<ITracesGatewayChedClient>();
    private readonly ISnsPublisher _sns = Substitute.For<ISnsPublisher>();
    private readonly IPollActivityStore _activityStore = Substitute.For<IPollActivityStore>();
    private readonly IOptions<TracesUpdatePublisherOptions> _options;
    private readonly TracesChedChangesJob _sut;

    public TracesChedChangesJobTests()
    {
        _options = TestTracesOptions.TracesUpdatePublisherOptions;
        _sut = new TracesChedChangesJob(
            _gateway,
            _sns,
            _activityStore,
            _options,
            NullLogger<TracesChedChangesJob>.Instance
        );
    }

    [Fact]
    public async Task ExecuteAsync_should_publish_all_updates_from_first_page()
    {
        // Arrange
        var context = CreateContext();

        var updates = new[]
        {
            new DefraUNVTDCHEDSummaryProfileItem
            {
                Id = "1",
                Origin = "Origin",
                Created = DateTime.UtcNow,
                Updated = DateTime.UtcNow,
            },
            new DefraUNVTDCHEDSummaryProfileItem
            {
                Id = "2",
                Origin = "Origin",
                Created = DateTime.UtcNow,
                Updated = DateTime.UtcNow,
            },
        };

        var response = new ApiResponse<DefraUNVTDCHEDSummaryProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDCHEDSummaryProfile
            {
                Items = updates,
                HasMore = true,
                Offset = 0,
                PageSize = 100,
            },
            new RefitSettings()
        );

        _gateway
            .FindChedUpdates(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), 100, 0, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(response));

        var response1 = new ApiResponse<DefraUNVTDCHEDSummaryProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDCHEDSummaryProfile
            {
                Items = [],
                HasMore = false,
                Offset = 0,
                PageSize = 100,
            },
            new RefitSettings()
        );
        _gateway
            .FindChedUpdates(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                100,
                100,
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(response1));

        // Act
        await _sut.ExecuteAsync(context, CancellationToken.None);

        // Assert
        await _sns.Received(2)
            .PublishAsync(
                "test-ched-internal-topic",
                Arg.Any<string>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                cancellationToken: Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExecuteAsync_should_stop_when_no_updates_returned()
    {
        // Arrange
        var context = CreateContext();

        var response = new ApiResponse<DefraUNVTDCHEDSummaryProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDCHEDSummaryProfile
            {
                Items = [],
                HasMore = false,
                Offset = 0,
                PageSize = 100,
            },
            new RefitSettings()
        );

        _gateway
            .FindChedUpdates(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(response));

        // Act
        await _sut.ExecuteAsync(context, CancellationToken.None);

        // Assert
        await _sns.DidNotReceive()
            .PublishAsync(
                Arg.Any<string>(),
                Arg.Any<IMessage>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExecuteAsync_should_use_watermark_range()
    {
        // Arrange
        var watermark = new WatermarkContext(
            new DateTimeOffset(2024, 01, 01, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 01, 02, 0, 0, 0, TimeSpan.Zero)
        );

        var context = CreateContext(watermark);

        var response = new ApiResponse<DefraUNVTDCHEDSummaryProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDCHEDSummaryProfile
            {
                Items = [],
                HasMore = false,
                Offset = 0,
                PageSize = 100,
            },
            new RefitSettings()
        );

        _gateway
            .FindChedUpdates(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(response));

        // Act
        await _sut.ExecuteAsync(context, CancellationToken.None);

        // Assert
        await _gateway
            .Received(1)
            .FindChedUpdates(
                watermark.Watermark.UtcDateTime,
                watermark.Now.UtcDateTime,
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExecuteAsync_should_increment_offset_per_page()
    {
        // Arrange
        var context = CreateContext();

        var callOffsets = new List<int>();

        _gateway
            .FindChedUpdates(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                var offset = call.ArgAt<int>(3);
                callOffsets.Add(offset);

                var list = new List<DefraUNVTDCHEDSummaryProfileItem>();
                for (var i = 0; i < 100; i++)
                {
                    list.Add(
                        new DefraUNVTDCHEDSummaryProfileItem
                        {
                            Id = (offset + 1).ToString(),
                            Origin = "Origin",
                            Created = DateTime.UtcNow,
                            Updated = DateTime.UtcNow,
                        }
                    );
                }

                var response = new ApiResponse<DefraUNVTDCHEDSummaryProfile>(
                    new HttpResponseMessage(HttpStatusCode.OK),
                    new DefraUNVTDCHEDSummaryProfile
                    {
                        Items = [.. list],
                        HasMore = true,
                        Offset = 0,
                        PageSize = 100,
                    },
                    new RefitSettings()
                );

                return Task.FromResult(response);
            });

        _gateway
            .FindChedUpdates(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<int>(),
                200,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Task.FromResult(
                    new ApiResponse<DefraUNVTDCHEDSummaryProfile>(
                        new HttpResponseMessage(HttpStatusCode.OK),
                        new DefraUNVTDCHEDSummaryProfile
                        {
                            Items = [],
                            HasMore = false,
                            Offset = 0,
                            PageSize = 100,
                        },
                        new RefitSettings()
                    )
                )
            );

        // Act
        await _sut.ExecuteAsync(context, CancellationToken.None);

        // Assert
        callOffsets.Should().ContainInOrder(0, 100);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRecordAPoll_WhenNoChangesHaveBeenFound()
    {
        var now = new DateTimeOffset(2026, 11, 30, 13, 5, 0, TimeSpan.Zero);
        var context = CreateContext(new WatermarkContext(now.AddMinutes(-5), now));

        _gateway
            .FindChedUpdates(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), 100, 0, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ChedResponse([])));

        await _sut.ExecuteAsync(context, CancellationToken.None);

        await _activityStore.Received(1).RecordPolledAsync("CHED", now, Arg.Any<CancellationToken>());
        await _activityStore
            .DidNotReceive()
            .RecordRetrievedAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRecordARetrieval_WhenChangesHaveBeenFound()
    {
        var now = new DateTimeOffset(2026, 11, 30, 13, 5, 0, TimeSpan.Zero);
        var context = CreateContext(new WatermarkContext(now.AddMinutes(-5), now));

        _gateway
            .FindChedUpdates(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), 100, 0, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    ChedResponse([
                        new DefraUNVTDCHEDSummaryProfileItem
                        {
                            Id = "1",
                            Origin = "Origin",
                            Created = DateTime.UtcNow,
                            Updated = DateTime.UtcNow,
                        },
                    ])
                )
            );

        await _sut.ExecuteAsync(context, CancellationToken.None);

        await _activityStore.Received(1).RecordPolledAsync("CHED", now, Arg.Any<CancellationToken>());
        await _activityStore.Received(1).RecordRetrievedAsync("CHED", now, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRecordAPollFailure_AndLeaveTheOtherTimestamps()
    {
        var now = new DateTimeOffset(2026, 12, 1, 9, 40, 0, TimeSpan.Zero);
        var polledAt = new DateTime(2026, 11, 28, 9, 41, 0, DateTimeKind.Utc);
        var retrievedAt = polledAt.AddMinutes(-3);
        var seeded = new PollActivityEntity
        {
            Id = "CHED",
            LastPolledAt = polledAt,
            LastRetrievedAt = retrievedAt,
            Topics = new()
            {
                ["trade_gateway_publisher_ched_updates"] = new TopicActivity { LastPublishedAt = retrievedAt },
            },
        };
        var activityStore = new RecordingPollActivityStore(seeded);
        var sut = new TracesChedChangesJob(
            _gateway,
            _sns,
            activityStore,
            _options,
            NullLogger<TracesChedChangesJob>.Instance
        );
        var context = CreateContext(new WatermarkContext(now.AddMinutes(-5), now));

        _gateway
            .FindChedUpdates(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), 100, 0, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<ApiResponse<DefraUNVTDCHEDSummaryProfile>>(
                    new InvalidOperationException("poll failed")
                )
            );

        var act = () => sut.ExecuteAsync(context, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("poll failed");

        activityStore.PollFailures.Should().ContainSingle().Which.Should().Be(now);
        activityStore.Document.Should().BeSameAs(seeded);
        activityStore.Document.LastPolledAt.Should().Be(polledAt);
        activityStore.Document.LastRetrievedAt.Should().Be(retrievedAt);
        activityStore.Document.Topics["trade_gateway_publisher_ched_updates"].LastPublishedAt.Should().Be(retrievedAt);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRecordJustOnePublish_ForMultipleChanges()
    {
        var now = new DateTimeOffset(2026, 12, 1, 9, 40, 0, TimeSpan.Zero);
        var context = CreateContext(new WatermarkContext(now.AddMinutes(-5), now));

        _gateway
            .FindChedUpdates(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), 100, 0, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ChedResponse([ChedSummary("1"), ChedSummary("2")])));

        await _sut.ExecuteAsync(context, CancellationToken.None);

        await _activityStore
            .Received(1)
            .RecordPublishedAsync("CHED", _options.Value.ChedInternalTopicArn, now, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRecordAFailure_AndThenRethrow()
    {
        var now = new DateTimeOffset(2026, 12, 1, 9, 40, 0, TimeSpan.Zero);
        var context = CreateContext(new WatermarkContext(now.AddMinutes(-5), now));

        _gateway
            .FindChedUpdates(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), 100, 0, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ChedResponse([ChedSummary("1")])));

        _sns.PublishAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                cancellationToken: Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromException(new InvalidOperationException("publish failed")));

        var act = () => _sut.ExecuteAsync(context, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("publish failed");
        await _activityStore
            .Received(1)
            .RecordPublishFailedAsync("CHED", _options.Value.ChedInternalTopicArn, now, Arg.Any<CancellationToken>());
        await _activityStore
            .DidNotReceive()
            .RecordPublishedAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRecordASuccessfulPublish_AndAFailure()
    {
        var now = new DateTimeOffset(2026, 12, 1, 9, 40, 0, TimeSpan.Zero);
        var context = CreateContext(new WatermarkContext(now.AddMinutes(-5), now));

        _gateway
            .FindChedUpdates(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), 100, 0, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ChedResponse([ChedSummary("1"), ChedSummary("2")])));

        var publishCount = 0;

        _sns.PublishAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                cancellationToken: Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
                ++publishCount == 1
                    ? Task.CompletedTask
                    : Task.FromException(new InvalidOperationException("publish failed"))
            );

        var act = () => _sut.ExecuteAsync(context, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("publish failed");
        await _activityStore
            .Received(1)
            .RecordPublishedAsync("CHED", _options.Value.ChedInternalTopicArn, now, Arg.Any<CancellationToken>());
        await _activityStore
            .Received(1)
            .RecordPublishFailedAsync("CHED", _options.Value.ChedInternalTopicArn, now, Arg.Any<CancellationToken>());
    }

    private static DefraUNVTDCHEDSummaryProfileItem ChedSummary(string id) =>
        new()
        {
            Id = id,
            Origin = "Origin",
            Created = DateTime.UtcNow,
            Updated = DateTime.UtcNow,
        };

    private sealed class RecordingPollActivityStore(PollActivityEntity document) : IPollActivityStore
    {
        public PollActivityEntity Document { get; } = document;

        public List<DateTimeOffset> PollFailures { get; } = [];

        public Task RecordPollFailedAsync(
            string dataType,
            DateTimeOffset at,
            CancellationToken cancellationToken = default
        )
        {
            PollFailures.Add(at);

            return Task.CompletedTask;
        }

        public Task RecordPolledAsync(
            string dataType,
            DateTimeOffset at,
            CancellationToken cancellationToken = default
        ) => throw new InvalidOperationException("A failed poll must not record a successful poll");

        public Task RecordRetrievedAsync(
            string dataType,
            DateTimeOffset at,
            CancellationToken cancellationToken = default
        ) => throw new InvalidOperationException("A failed poll must not record a retrieval");

        public Task RecordPublishedAsync(
            string dataType,
            string topicName,
            DateTimeOffset at,
            CancellationToken cancellationToken = default
        ) => throw new InvalidOperationException("A failed poll must not record a publish");

        public Task RecordPublishFailedAsync(
            string dataType,
            string topicName,
            DateTimeOffset at,
            CancellationToken cancellationToken = default
        ) => throw new InvalidOperationException("A failed poll must not record a publish failure");

        public Task<IReadOnlyList<PollActivityEntity>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PollActivityEntity>>([Document]);
    }

    private static ApiResponse<DefraUNVTDCHEDSummaryProfile> ChedResponse(DefraUNVTDCHEDSummaryProfileItem[] items) =>
        new(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDCHEDSummaryProfile
            {
                Items = items,
                HasMore = false,
                Offset = 0,
                PageSize = 100,
            },
            new RefitSettings()
        );

    private static JobContext CreateContext(WatermarkContext? watermark = null)
    {
        var context = new JobContext("JobId", "TestJob", new JobSettings());

        watermark ??= new WatermarkContext(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow);

        context.Set(watermark);

        return context;
    }
}
