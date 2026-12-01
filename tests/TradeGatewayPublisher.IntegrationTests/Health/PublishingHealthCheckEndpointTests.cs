using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace TradeGatewayPublisher.IntegrationTests.Health;

[Trait("Category", "IntegrationTest")]
[Collection(NonParallelCollection.Name)]
public class PublishingHealthCheckEndpointTests(IntegrationTestFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HealthAll_WhenPublishingHasBeenRecorded_ReturnsExpectedResponse()
    {
        var snsTopic = $"topic-sns-{Guid.NewGuid():N}";
        var asbTopic = $"topic-asb-{Guid.NewGuid():N}";
        var publishedAt = new DateTimeOffset(2026, 11, 30, 13, 5, 0, TimeSpan.Zero);
        var failedAt = publishedAt.AddMinutes(1);

        using var scope = fixture.Factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IPublishActivityStore>();
        await store.RecordPublishedAsync(PublishTransport.Sns, snsTopic, publishedAt, Ct);
        await store.RecordPublishedAsync(PublishTransport.Asb, asbTopic, publishedAt, Ct);
        await store.RecordFailedAsync(PublishTransport.Asb, asbTopic, failedAt, Ct);

        using var response = await fixture.Client.GetAsync("health/all", Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().BeOneOf([HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable], body);

        using var json = JsonDocument.Parse(body);
        var data = json.RootElement.GetProperty("results").GetProperty("publishing").GetProperty("data");

        data.TryGetProperty($"sns.{snsTopic}", out var sns).Should().BeTrue();
        sns.GetProperty("lastPublishedAt").GetString().Should().Be("2026-11-30T13:05:00Z");
        sns.GetProperty("lastFailedAt").ValueKind.Should().Be(JsonValueKind.Null);

        data.TryGetProperty($"asb.{asbTopic}", out var asb).Should().BeTrue();
        asb.GetProperty("lastPublishedAt").GetString().Should().Be("2026-11-30T13:05:00Z");
        asb.GetProperty("lastFailedAt").GetString().Should().Be("2026-11-30T13:06:00Z");
    }
}
