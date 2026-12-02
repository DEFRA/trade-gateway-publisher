using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Testing.Data;

namespace Infrastructure.Tests.Activity;

public class PublishActivityStoreTests
{
    private const string TopicName = "trade_gateway_publisher_ched_stream_internal";
    private static readonly string s_topicArn = $"arn:aws:sns:eu-west-2:000000000000:{TopicName}.fifo";

    private static readonly DateTimeOffset s_publishedAt = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset s_failedAt = new(2026, 11, 27, 10, 20, 0, TimeSpan.Zero);

    private readonly FakeCollection<PublishActivityEntity> _collection = new();

    [Fact]
    public async Task RecordPublishedAsync_NewTopic_CreatesDocumentWithTransportAndPublishedTimestamp()
    {
        await CreateSut().RecordPublishedAsync(PublishTransport.Asb, "trade-gateway-publisher-ched", s_publishedAt);

        var document = _collection._items.Should().ContainSingle().Subject;
        document.Id.Should().Be("trade-gateway-publisher-ched");
        document.Transport.Should().Be(PublishTransport.Asb);
        document.LastPublishedAt.Should().Be(s_publishedAt.UtcDateTime);
        document.LastFailedAt.Should().BeNull();
    }

    [Fact]
    public async Task RecordPublishedAsync_SnsTopicArn_StoresTheTopicNameWithoutArnOrFifo()
    {
        await CreateSut().RecordPublishedAsync(PublishTransport.Sns, s_topicArn, s_publishedAt);

        _collection._items.Should().ContainSingle().Subject.Id.Should().Be(TopicName);
    }

    [Fact]
    public async Task RecordPublishedAsync_ExistingTopic_UpdatesTheSameDocument()
    {
        var sut = CreateSut();

        await sut.RecordPublishedAsync(PublishTransport.Sns, s_topicArn, s_publishedAt);
        await sut.RecordPublishedAsync(PublishTransport.Sns, s_topicArn, s_failedAt);

        var document = _collection._items.Should().ContainSingle().Subject;
        document.LastPublishedAt.Should().Be(s_failedAt.UtcDateTime);
    }

    [Fact]
    public async Task RecordFailedAsync_NewTopic_SetsOnlyTheFailureTimestamp()
    {
        await CreateSut().RecordFailedAsync(PublishTransport.Sns, s_topicArn, s_failedAt);

        var document = _collection._items.Should().ContainSingle().Subject;
        document.LastFailedAt.Should().Be(s_failedAt.UtcDateTime);
        document.LastPublishedAt.Should().BeNull();
    }

    [Fact]
    public async Task RecordFailedAsync_AfterPublish_KeepsThePublishedTimestamp()
    {
        var sut = CreateSut();

        await sut.RecordPublishedAsync(PublishTransport.Sns, s_topicArn, s_publishedAt);
        await sut.RecordFailedAsync(PublishTransport.Sns, s_topicArn, s_failedAt);

        var document = _collection._items.Should().ContainSingle().Subject;
        document.LastPublishedAt.Should().Be(s_publishedAt.UtcDateTime);
        document.LastFailedAt.Should().Be(s_failedAt.UtcDateTime);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsEveryTopic()
    {
        var sut = CreateSut();

        await sut.RecordPublishedAsync(PublishTransport.Sns, s_topicArn, s_publishedAt);
        await sut.RecordPublishedAsync(PublishTransport.Asb, "trade-gateway-publisher-intra", s_failedAt);

        var rows = await sut.GetAllAsync();

        rows.Select(x => x.Id).Should().BeEquivalentTo(TopicName, "trade-gateway-publisher-intra");
    }

    private PublishActivityStore CreateSut() => new(_collection.Collection, NullLogger<PublishActivityStore>.Instance);
}
