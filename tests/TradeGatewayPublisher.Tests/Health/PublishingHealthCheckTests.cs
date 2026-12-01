using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NSubstitute;
using TradeGatewayPublisher.Health;

namespace TradeGatewayPublisher.Tests.Health;

public class PublishingHealthCheckTests
{
    private readonly IPublishActivityStore _store = Substitute.For<IPublishActivityStore>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CheckHealthAsync_ReturnsCorrectResponse()
    {
        var publishedAt = new DateTime(2026, 11, 27, 10, 15, 0, DateTimeKind.Utc);
        var failedAt = publishedAt.AddMinutes(5);
        _store
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<IReadOnlyList<PublishActivityEntity>>([
                    new PublishActivityEntity
                    {
                        Id = "trade_gateway_publisher_ched_stream_internal",
                        Transport = PublishTransport.Sns,
                        LastPublishedAt = publishedAt,
                    },
                    new PublishActivityEntity
                    {
                        Id = "trade-gateway-publisher-ched",
                        Transport = PublishTransport.Asb,
                        LastPublishedAt = publishedAt,
                        LastFailedAt = failedAt,
                    },
                ])
            );

        var result = await CreateSut().CheckHealthAsync(new HealthCheckContext(), Ct);

        result.Status.Should().Be(HealthStatus.Healthy);
        result
            .Data.Keys.Should()
            .BeEquivalentTo("sns.trade_gateway_publisher_ched_stream_internal", "asb.trade-gateway-publisher-ched");

        var sns = (PublishingHealthCheck.PublishActivityView)
            result.Data["sns.trade_gateway_publisher_ched_stream_internal"];
        sns.LastPublishedAt.Should().Be(publishedAt);
        sns.LastFailedAt.Should().BeNull();

        var asb = (PublishingHealthCheck.PublishActivityView)result.Data["asb.trade-gateway-publisher-ched"];
        asb.LastPublishedAt.Should().Be(publishedAt);
        asb.LastFailedAt.Should().Be(failedAt);
    }

    [Fact]
    public async Task CheckHealthAsync_NothingRecorded_ReturnsHealthyWithNoData()
    {
        _store
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PublishActivityEntity>>([]));

        var result = await CreateSut().CheckHealthAsync(new HealthCheckContext(), Ct);

        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data.Should().BeEmpty();
    }

    private PublishingHealthCheck CreateSut() =>
        new(
            new ServiceCollection()
                .AddScoped(_ => _store)
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>()
        );
}
