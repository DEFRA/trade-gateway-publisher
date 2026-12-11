using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace TradeGatewayPublisher.IntegrationTests.Health;

[Trait("Category", "IntegrationTest")]
[Collection(NonParallelCollection.Name)]
public class PollingActivityEndpointTests(IntegrationTestFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HealthActivity_WhenPollingHasBeenRecorded_ReturnsExpectedResponse()
    {
        var polledAt = new DateTime(2026, 11, 30, 13, 5, 0, DateTimeKind.Utc);
        var chedDataType = $"POLL-{Guid.NewGuid():N}";
        var itahcDataType = $"POLL-{Guid.NewGuid():N}";

        var chedActivity = new PollActivityEntity
        {
            Id = chedDataType,
            LastPolledAt = polledAt,
            LastRetrievedAt = polledAt.AddMinutes(-1),
            LastFailedAt = polledAt.AddMinutes(-2),
        };
        var itahcActivity = new PollActivityEntity { Id = itahcDataType, LastPolledAt = polledAt };

        foreach (var entity in new[] { chedActivity, itahcActivity })
            await Collection.ReplaceOneAsync(
                x => x.Id == entity.Id,
                entity,
                new ReplaceOptions { IsUpsert = true },
                Ct
            );

        using var response = await fixture.Client.GetAsync("health/activity", Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);

        using var json = JsonDocument.Parse(body);
        var polling = json.RootElement.GetProperty("polling").EnumerateArray().ToList();

        var ched = polling.Single(x => x.GetProperty("dataType").GetString() == chedDataType);
        ched.GetProperty("lastPolledAt").GetString().Should().Be("2026-11-30T13:05:00Z");
        ched.GetProperty("lastRetrievedAt").GetString().Should().Be("2026-11-30T13:04:00Z");
        ched.GetProperty("lastFailedAt").GetString().Should().Be("2026-11-30T13:03:00Z");

        var itahc = polling.Single(x => x.GetProperty("dataType").GetString() == itahcDataType);
        itahc.GetProperty("lastRetrievedAt").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private IMongoCollection<PollActivityEntity> Collection =>
        fixture
            .Factory.Services.GetRequiredService<IMongoDatabase>()
            .GetCollection<PollActivityEntity>("poll_activity");
}
