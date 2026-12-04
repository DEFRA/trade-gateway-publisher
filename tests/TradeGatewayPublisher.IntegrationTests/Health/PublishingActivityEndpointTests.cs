using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace TradeGatewayPublisher.IntegrationTests.Health;

[Trait("Category", "IntegrationTest")]
[Collection(NonParallelCollection.Name)]
public class PublishingActivityEndpointTests(IntegrationTestFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HealthActivity_WhenPublishingHasBeenRecorded_ReturnsExpectedResponse()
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

        using var response = await fixture.Client.GetAsync("health/activity", Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);

        using var json = JsonDocument.Parse(body);
        var publishing = json.RootElement.GetProperty("publishing").EnumerateArray().ToList();

        var sns = publishing.Single(x => x.GetProperty("queueOrTopicName").GetString() == snsTopic);
        sns.GetProperty("transport").GetString().Should().Be("sns");
        sns.GetProperty("lastPublishedAt").GetString().Should().Be("2026-11-30T13:05:00Z");
        sns.GetProperty("lastFailedAt").ValueKind.Should().Be(JsonValueKind.Null);

        var asb = publishing.Single(x => x.GetProperty("queueOrTopicName").GetString() == asbTopic);
        asb.GetProperty("transport").GetString().Should().Be("asb");
        asb.GetProperty("lastPublishedAt").GetString().Should().Be("2026-11-30T13:05:00Z");
        asb.GetProperty("lastFailedAt").GetString().Should().Be("2026-11-30T13:06:00Z");
    }
}
