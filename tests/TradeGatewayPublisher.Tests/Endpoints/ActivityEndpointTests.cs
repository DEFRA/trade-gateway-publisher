using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Infrastructure.Messaging;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using NSubstitute;
using TradeGatewayPublisher.Endpoints;

namespace TradeGatewayPublisher.Tests.Endpoints;

public class ActivityEndpointTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IOptions<TracesServiceBusOptions> UnnamedAsbTopics =>
        Options.Create(
            new TracesServiceBusOptions
            {
                ChedTopics = [],
                IntraTopics = [],
                ClassificationTreeNodeTopics = [],
                AsbConnections = [],
            }
        );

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
            UnnamedAsbTopics,
            Ct
        );

        var response = result.Value!;

        response.Polling.Select(x => x.DataType).Should().Equal("CHED", "ITAHC");
        response.Polling[0].LastRetrievedAt.Should().Be(polledAt);
        response.Polling[1].LastRetrievedAt.Should().BeNull();
        response.Publishing.Should().BeEmpty();
    }

    [Fact]
    public async Task GetActivity_NamesPublishingEntriesFromTheTopicTheyPublishTo()
    {
        var publishedAt = new DateTime(2026, 11, 30, 13, 5, 0, DateTimeKind.Utc);

        var publishStore = Substitute.For<IPublishActivityStore>();
        publishStore
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<IReadOnlyList<PublishActivityEntity>>([
                    new PublishActivityEntity
                    {
                        Id = "trade_gateway_publisher_ched_updates",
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
                    new PublishActivityEntity
                    {
                        Id = "trade_gateway_publisher_refdata_updates",
                        Transport = PublishTransport.Sns,
                        LastPublishedAt = publishedAt,
                    },
                ])
            );

        var pollStore = Substitute.For<IPollActivityStore>();
        pollStore
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PollActivityEntity>>([]));

        var asbTopics = Options.Create(
            new TracesServiceBusOptions
            {
                ChedTopics =
                [
                    new PublishTopic
                    {
                        PublishKey = "MDM",
                        ConnectionKey = "MDM",
                        TopicName = "traces-ched",
                        Name = "CHED (ASB)",
                    },
                ],
                IntraTopics = [],
                ClassificationTreeNodeTopics = [],
                AsbConnections = [new AsbConnection { ConnectionKey = "MDM" }],
            }
        );

        Ok<EndpointRouteBuilderExtensions.ActivityResponse> result = await EndpointRouteBuilderExtensions.GetActivity(
            pollStore,
            publishStore,
            asbTopics,
            Ct
        );

        var response = result.Value!;

        response
            .Publishing.Select(x => x.QueueOrTopicName)
            .Should()
            .Equal("traces-ched", "trade_gateway_publisher_ched_updates", "trade_gateway_publisher_refdata_updates");

        response.Publishing[0].Name.Should().Be("CHED (ASB)");
        response.Publishing[1].Name.Should().Be("trade_gateway_publisher_ched_updates");
        response.Publishing[2].Name.Should().Be("trade_gateway_publisher_refdata_updates");
        response.Publishing[0].Transport.Should().Be("asb");
        response.Publishing[1].Transport.Should().Be("sns");
        response.Publishing[0].LastFailedAt.Should().Be(publishedAt);
        response.Publishing[2].LastFailedAt.Should().BeNull();
    }
}
