using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NSubstitute;
using TradeGatewayPublisher.Health;

namespace TradeGatewayPublisher.Tests.Health;

public class PollingHealthCheckTests
{
    private readonly IPollActivityStore _store = Substitute.For<IPollActivityStore>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CheckHealthAsync_ReturnsCorrectResponse()
    {
        var polledAt = new DateTime(2026, 11, 27, 10, 15, 0, DateTimeKind.Utc);
        var retrievedAt = polledAt.AddMinutes(1);
        var failedAt = polledAt.AddMinutes(-2);
        _store
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<IReadOnlyList<PollActivityEntity>>([
                    new PollActivityEntity
                    {
                        Id = "CHED",
                        LastPolledAt = polledAt,
                        LastRetrievedAt = retrievedAt,
                        LastFailedAt = failedAt,
                        Topics = new Dictionary<string, TopicActivity>
                        {
                            ["trade_gateway_publisher_ched_updates"] = new() { LastPublishedAt = polledAt },
                        },
                    },
                    new PollActivityEntity { Id = "ITAHC", LastPolledAt = polledAt },
                ])
            );

        var result = await CreateSut().CheckHealthAsync(new HealthCheckContext(), Ct);

        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data.Keys.Should().BeEquivalentTo("CHED", "ITAHC");

        var ched = (PollingHealthCheck.PollingActivityView)result.Data["CHED"];
        ched.LastPolledAt.Should().Be(polledAt);
        ched.LastRetrievedAt.Should().Be(retrievedAt);
        ched.LastFailedAt.Should().Be(failedAt);
        ched.Topics.Should().ContainKey("trade_gateway_publisher_ched_updates");
        ched.Topics["trade_gateway_publisher_ched_updates"].LastPublishedAt.Should().Be(polledAt);
    }

    [Fact]
    public async Task CheckHealthAsync_NothingRecorded_ReturnsHealthyWithNoData()
    {
        _store
            .GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PollActivityEntity>>([]));

        var result = await CreateSut().CheckHealthAsync(new HealthCheckContext(), Ct);

        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data.Should().BeEmpty();
    }

    private PollingHealthCheck CreateSut() =>
        new(
            new ServiceCollection()
                .AddScoped(_ => _store)
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>()
        );
}
