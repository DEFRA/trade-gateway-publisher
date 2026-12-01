using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace TradeGatewayPublisher.IntegrationTests.Health;

[Trait("Category", "IntegrationTest")]
[Collection(NonParallelCollection.Name)]
public class PollingHealthCheckEndpointTests(IntegrationTestFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HealthAll_WhenPollingHasBeenRecorded_ReturnsExpectedResponse()
    {
        var polledAt = new DateTime(2026, 11, 30, 13, 5, 0, DateTimeKind.Utc);
        var chedActivity = new PollActivityEntity
        {
            Id = "CHED",
            LastPolledAt = polledAt,
            LastRetrievedAt = polledAt.AddMinutes(-1),
            LastFailedAt = polledAt.AddMinutes(-2),
            Topics = new Dictionary<string, TopicActivity>
            {
                ["trade_gateway_publisher_ched_updates"] = new() { LastPublishedAt = polledAt.AddMinutes(-1) },
            },
        };
        var itahcActivity = new PollActivityEntity { Id = "ITAHC", LastPolledAt = polledAt };

        foreach (var entity in new[] { chedActivity, itahcActivity })
            await Collection.ReplaceOneAsync(
                x => x.Id == entity.Id,
                entity,
                new ReplaceOptions { IsUpsert = true },
                Ct
            );

        using var response = await fixture.Client.GetAsync("health/all", Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().BeOneOf([HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable], body);

        using var json = JsonDocument.Parse(body);
        var polling = json.RootElement.GetProperty("results").GetProperty("polling");

        polling.GetProperty("status").GetString().Should().Be("Healthy");

        var data = polling.GetProperty("data");
        data.TryGetProperty("ched", out var ched).Should().BeTrue();
        ched.GetProperty("lastPolledAt").GetString().Should().Be("2026-11-30T13:05:00Z");
        ched.GetProperty("lastRetrievedAt").GetString().Should().Be("2026-11-30T13:04:00Z");
        ched.GetProperty("lastFailedAt").GetString().Should().Be("2026-11-30T13:03:00Z");

        var topic = ched.GetProperty("topics").GetProperty("trade_gateway_publisher_ched_updates");
        topic.GetProperty("lastPublishedAt").GetString().Should().Be("2026-11-30T13:04:00Z");
        topic.GetProperty("lastFailedAt").ValueKind.Should().Be(JsonValueKind.Null);

        data.GetProperty("itahc").GetProperty("lastRetrievedAt").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private IMongoCollection<PollActivityEntity> Collection =>
        fixture
            .Factory.Services.GetRequiredService<IMongoDatabase>()
            .GetCollection<PollActivityEntity>("poll_activity");
}
