using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;

namespace TradeGatewayPublisher.IntegrationTests.PollingActivity;

[Trait("Category", "IntegrationTest")]
[Collection(NonParallelCollection.Name)]
public class PollActivityStoreTests(IntegrationTestFixture fixture)
{
    private const string TopicArn = "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_ched_updates.fifo";
    private const string TopicName = "trade_gateway_publisher_ched_updates";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RecordPolledAsync_NewDataType_CreatesDocumentWithPollTimestampOnly()
    {
        var dataType = UniqueDataType();
        var polledAt = new DateTimeOffset(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);

        await CreateStore().RecordPolledAsync(dataType, polledAt, Ct);

        var document = await FindAsync(dataType);
        document.LastPolledAt.Should().Be(polledAt.UtcDateTime);
        document.LastRetrievedAt.Should().BeNull();
        document.Topics.Should().BeEmpty();
    }

    [Fact]
    public async Task RecordRetrievedAsync_ExistingDataType_UpdatesTheSameDocument()
    {
        var dataType = UniqueDataType();
        var polledAt = new DateTimeOffset(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
        var retrievedAt = polledAt.AddSeconds(2);

        var store = CreateStore();
        await store.RecordPolledAsync(dataType, polledAt, Ct);
        await store.RecordRetrievedAsync(dataType, retrievedAt, Ct);

        var documents = await FindAllAsync(dataType);
        documents.Should().ContainSingle();
        documents[0].LastPolledAt.Should().Be(polledAt.UtcDateTime);
        documents[0].LastRetrievedAt.Should().Be(retrievedAt.UtcDateTime);
    }

    [Fact]
    public async Task RecordPublishFailedAsync_AfterPublish_KeepsPublishTimestampAndStripsFifo()
    {
        var dataType = UniqueDataType();
        var publishedAt = new DateTimeOffset(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
        var failedAt = publishedAt.AddMinutes(5);

        var store = CreateStore();
        await store.RecordPublishedAsync(dataType, TopicArn, publishedAt, Ct);
        await store.RecordPublishFailedAsync(dataType, TopicArn, failedAt, Ct);

        var document = await FindAsync(dataType);
        document.Topics.Should().ContainKey(TopicName);
        document.Topics[TopicName].LastPublishedAt.Should().Be(publishedAt.UtcDateTime);
        document.Topics[TopicName].LastFailedAt.Should().Be(failedAt.UtcDateTime);
    }

    [Fact]
    public async Task RecordPollFailedAsync_AfterPoll_KeepsPollTimestamps()
    {
        var dataType = UniqueDataType();
        var polledAt = new DateTimeOffset(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
        var failedAt = polledAt.AddMinutes(5);

        var store = CreateStore();
        await store.RecordPolledAsync(dataType, polledAt, Ct);
        await store.RecordPollFailedAsync(dataType, failedAt, Ct);

        var document = await FindAsync(dataType);
        document.LastPolledAt.Should().Be(polledAt.UtcDateTime);
        document.LastFailedAt.Should().Be(failedAt.UtcDateTime);
        document.LastRetrievedAt.Should().BeNull();
    }

    private static string UniqueDataType() => $"dataType-{Guid.NewGuid():N}";

    private PollActivityStore CreateStore() => new(Collection, NullLogger<PollActivityStore>.Instance);

    private IMongoCollection<PollActivityEntity> Collection =>
        fixture
            .Factory.Services.GetRequiredService<IMongoDatabase>()
            .GetCollection<PollActivityEntity>("poll_activity");

    private async Task<PollActivityEntity> FindAsync(string dataType)
    {
        using var cursor = await Collection.FindAsync(x => x.Id == dataType, cancellationToken: Ct);

        return await cursor.SingleAsync(Ct);
    }

    private async Task<List<PollActivityEntity>> FindAllAsync(string dataType)
    {
        using var cursor = await Collection.FindAsync(x => x.Id == dataType, cancellationToken: Ct);

        return await cursor.ToListAsync(Ct);
    }
}
