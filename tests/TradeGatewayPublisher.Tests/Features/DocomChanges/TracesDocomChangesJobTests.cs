using System.Net;
using AwesomeAssertions;
using Defra.TradeImports.Messaging;
using Defra.TradeImports.Messaging.Publishing;
using Infrastructure.Scheduler;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Refit;
using Trade.Gateway.Api.Client.Clients;
using Trade.Gateway.Api.Contract.Certificate;
using TradeGatewayPublisher.Config;
using TradeGatewayPublisher.Features.DocomChanges;

namespace TradeGatewayPublisher.Tests.Features.DocomChanges;

public class TracesDocomChangesJobTests
{
    private readonly ITracesGatewayDocomClient _gateway = Substitute.For<ITracesGatewayDocomClient>();
    private readonly ISnsPublisher _sns = Substitute.For<ISnsPublisher>();
    private readonly IOptions<TracesUpdatePublisherOptions> _options;
    private readonly TracesDocomChangesJob _sut;

    public TracesDocomChangesJobTests()
    {
        _options = TestTracesOptions.TracesUpdatePublisherOptions;
        _sut = new TracesDocomChangesJob(_gateway, _sns, _options, NullLogger<TracesDocomChangesJob>.Instance);
    }

    [Fact]
    public async Task ExecuteAsync_should_publish_all_updates_from_first_page()
    {
        // Arrange
        var context = CreateContext();

        var updates = new[]
        {
            new DefraUNVTDDOCOMSummaryProfileItem
            {
                Id = "1",
                Origin = "Origin",
                Destination = "Destination",
                Created = DateTime.UtcNow,
                Updated = DateTime.UtcNow,
            },
            new DefraUNVTDDOCOMSummaryProfileItem
            {
                Id = "2",
                Origin = "Origin",
                Destination = "Destination",
                Created = DateTime.UtcNow,
                Updated = DateTime.UtcNow,
            },
        };

        var response = new ApiResponse<DefraUNVTDDOCOMSummaryProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDDOCOMSummaryProfile
            {
                Items = updates,
                HasMore = true,
                Offset = 0,
                PageSize = 100,
            },
            new RefitSettings()
        );

        _gateway
            .FindDocomUpdates(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                100,
                0,
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(response));

        var response1 = new ApiResponse<DefraUNVTDDOCOMSummaryProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDDOCOMSummaryProfile
            {
                Items = [],
                HasMore = false,
                Offset = 0,
                PageSize = 100,
            },
            new RefitSettings()
        );
        _gateway
            .FindDocomUpdates(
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
                "test-docom-internal-topic",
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

        var response = new ApiResponse<DefraUNVTDDOCOMSummaryProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDDOCOMSummaryProfile
            {
                Items = [],
                HasMore = false,
                Offset = 0,
                PageSize = 100,
            },
            new RefitSettings()
        );

        _gateway
            .FindDocomUpdates(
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

        var response = new ApiResponse<DefraUNVTDDOCOMSummaryProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDDOCOMSummaryProfile
            {
                Items = [],
                HasMore = false,
                Offset = 0,
                PageSize = 100,
            },
            new RefitSettings()
        );

        _gateway
            .FindDocomUpdates(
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
            .FindDocomUpdates(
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
            .FindDocomUpdates(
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

                var list = new List<DefraUNVTDDOCOMSummaryProfileItem>();
                for (var i = 0; i < 100; i++)
                {
                    list.Add(
                        new DefraUNVTDDOCOMSummaryProfileItem
                        {
                            Id = (offset + 1).ToString(),
                            Origin = "Origin",
                            Destination = "Destination",
                            Created = DateTime.UtcNow,
                            Updated = DateTime.UtcNow,
                        }
                    );
                }

                var response = new ApiResponse<DefraUNVTDDOCOMSummaryProfile>(
                    new HttpResponseMessage(HttpStatusCode.OK),
                    new DefraUNVTDDOCOMSummaryProfile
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
            .FindDocomUpdates(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<int>(),
                200,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Task.FromResult(
                    new ApiResponse<DefraUNVTDDOCOMSummaryProfile>(
                        new HttpResponseMessage(HttpStatusCode.OK),
                        new DefraUNVTDDOCOMSummaryProfile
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

    private static JobContext CreateContext(WatermarkContext? watermark = null)
    {
        var context = new JobContext("JobId", "TestJob", new JobSettings());

        watermark ??= new WatermarkContext(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow);

        context.Set(watermark);

        return context;
    }
}
