using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using NSubstitute;
using TradeGatewayPublisher.Endpoints;

namespace TradeGatewayPublisher.Tests.Endpoints;

public class ActivityEndpointTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetActivity_ReturnsPollingOrderedByDataType()
    {
        var polledAt = new DateTime(2026, 11, 30, 13, 5, 0, DateTimeKind.Utc);

        var pollStore = Substitute.For<IPollActivityStore>();
        pollStore
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<IReadOnlyList<PollActivityEntity>>([
                    new PollActivityEntity { Id = "ITAHC", LastPolledAt = polledAt },
                    new PollActivityEntity
                    {
                        Id = "CHED",
                        LastPolledAt = polledAt,
                        LastRetrievedAt = polledAt,
                        LastFailedAt = polledAt,
                    },
                ])
            );

        var publishStore = Substitute.For<IPublishActivityStore>();
        publishStore
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PublishActivityEntity>>([]));

        Ok<EndpointRouteBuilderExtensions.ActivityResponse> result = await EndpointRouteBuilderExtensions.GetActivity(
            pollStore,
            publishStore,
            Ct
        );

        var response = result.Value!;

        response.Polling.Select(x => x.DataType).Should().Equal("CHED", "ITAHC");
        response.Polling[0].LastRetrievedAt.Should().Be(polledAt);
        response.Polling[1].LastRetrievedAt.Should().BeNull();
        response.Publishing.Should().BeEmpty();
    }

    [Fact]
    public async Task GetActivity_ReturnsPublishingOrderedByQueueOrTopicNameWithTransportName()
    {
        var publishedAt = new DateTime(2026, 11, 30, 13, 5, 0, DateTimeKind.Utc);

        var publishStore = Substitute.For<IPublishActivityStore>();
        publishStore
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<IReadOnlyList<PublishActivityEntity>>([
                    new PublishActivityEntity
                    {
                        Id = "traces-intra",
                        Transport = PublishTransport.Sns,
                        LastPublishedAt = publishedAt,
                    },
                    new PublishActivityEntity
                    {
                        Id = "traces-ched",
                        Transport = PublishTransport.Asb,
                        LastPublishedAt = publishedAt,
                        LastFailedAt = publishedAt,
                    },
                ])
            );

        var pollStore = Substitute.For<IPollActivityStore>();
        pollStore
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PollActivityEntity>>([]));

        Ok<EndpointRouteBuilderExtensions.ActivityResponse> result = await EndpointRouteBuilderExtensions.GetActivity(
            pollStore,
            publishStore,
            Ct
        );

        var response = result.Value!;

        response.Publishing.Select(x => x.QueueOrTopicName).Should().Equal("traces-ched", "traces-intra");
        response.Publishing[0].Transport.Should().Be("asb");
        response.Publishing[0].LastFailedAt.Should().Be(publishedAt);
        response.Publishing[1].Transport.Should().Be("sns");
        response.Publishing[1].LastFailedAt.Should().BeNull();
    }
}
