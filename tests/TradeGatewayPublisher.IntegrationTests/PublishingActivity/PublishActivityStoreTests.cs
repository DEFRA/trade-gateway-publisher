using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;

namespace TradeGatewayPublisher.IntegrationTests.PublishingActivity;

[Trait("Category", "IntegrationTest")]
[Collection(NonParallelCollection.Name)]
public class PublishActivityStoreTests(IntegrationTestFixture fixture)
{
    private const string TopicArn = "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_ched_updates.fifo";
    private const string TopicName = "trade_gateway_publisher_ched_updates";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RecordPublishedAsync_NewTopic_CreatesDocumentWithTransportAndPublishTimestampOnly()
    {
        var topic = UniqueTopic();
        var publishedAt = new DateTimeOffset(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

        await CreateStore().RecordPublishedAsync(PublishTransport.Asb, topic, publishedAt, Ct);

        var document = await FindAsync(topic);
        document.Transport.Should().Be(PublishTransport.Asb);
        document.LastPublishedAt.Should().Be(publishedAt.UtcDateTime);
        document.LastFailedAt.Should().BeNull();
    }

    [Fact]
    public async Task RecordPublishedAsync_SameTopicTwice_UpdatesTheSameDocument()
    {
        var topic = UniqueTopic();
        var first = new DateTimeOffset(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
        var second = first.AddMinutes(1);

        var store = CreateStore();
        await store.RecordPublishedAsync(PublishTransport.Sns, topic, first, Ct);
        await store.RecordPublishedAsync(PublishTransport.Sns, topic, second, Ct);

        var documents = await FindAllAsync(topic);
        documents.Should().ContainSingle();
        documents[0].LastPublishedAt.Should().Be(second.UtcDateTime);
    }

    [Fact]
    public async Task RecordFailedAsync_AfterPublish_KeepsThePublishTimestamp()
    {
        var topic = UniqueTopic();
        var publishedAt = new DateTimeOffset(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
        var failedAt = publishedAt.AddMinutes(5);

        var store = CreateStore();
        await store.RecordPublishedAsync(PublishTransport.Asb, topic, publishedAt, Ct);
        await store.RecordFailedAsync(PublishTransport.Asb, topic, failedAt, Ct);

        var document = await FindAsync(topic);
        document.LastPublishedAt.Should().Be(publishedAt.UtcDateTime);
        document.LastFailedAt.Should().Be(failedAt.UtcDateTime);
    }

    [Fact]
    public async Task RecordPublishedAsync_TopicArn_StripsTheArnAndFifo()
    {
        var publishedAt = new DateTimeOffset(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

        await CreateStore().RecordPublishedAsync(PublishTransport.Sns, TopicArn, publishedAt, Ct);

        var document = await FindAsync(TopicName);
        document.Transport.Should().Be(PublishTransport.Sns);
        document.LastPublishedAt.Should().Be(publishedAt.UtcDateTime);
    }

    private static string UniqueTopic() => $"topic-{Guid.NewGuid():N}";

    private PublishActivityStore CreateStore() => new(Collection, NullLogger<PublishActivityStore>.Instance);

    private IMongoCollection<PublishActivityEntity> Collection =>
        fixture
            .Factory.Services.GetRequiredService<IMongoDatabase>()
            .GetCollection<PublishActivityEntity>("publish_activity");

    private async Task<PublishActivityEntity> FindAsync(string topic)
    {
        using var cursor = await Collection.FindAsync(x => x.Id == topic, cancellationToken: Ct);

        return await cursor.SingleAsync(Ct);
    }

    private async Task<List<PublishActivityEntity>> FindAllAsync(string topic)
    {
        using var cursor = await Collection.FindAsync(x => x.Id == topic, cancellationToken: Ct);

        return await cursor.ToListAsync(Ct);
    }
}
