using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Testing.Data;

namespace Infrastructure.Tests.Activity;

public class PollActivityStoreTests
{
    private const string DataType = "CHED";

    private static readonly DateTimeOffset s_polledAt = new(2026, 11, 27, 10, 15, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset s_retrievedAt = new(2026, 11, 27, 10, 16, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset s_failedAt = new(2026, 11, 27, 10, 17, 0, TimeSpan.Zero);

    private readonly FakeCollection<PollActivityEntity> _collection = new();

    [Fact]
    public async Task RecordPolledAsync_NewDataType_CreatesDocumentWithOnlyThePollTimestamp()
    {
        await CreateSut().RecordPolledAsync(DataType, s_polledAt);

        var document = _collection._items.Should().ContainSingle().Subject;
        document.Id.Should().Be(DataType);
        document.LastPolledAt.Should().Be(s_polledAt.UtcDateTime);
        document.LastRetrievedAt.Should().BeNull();
        document.LastFailedAt.Should().BeNull();
    }

    [Fact]
    public async Task RecordRetrievedAsync_ExistingDataType_SetsOnlyTheRetrievedTimestamp()
    {
        var sut = CreateSut();

        await sut.RecordPolledAsync(DataType, s_polledAt);
        await sut.RecordRetrievedAsync(DataType, s_retrievedAt);

        var document = _collection._items.Should().ContainSingle().Subject;
        document.LastPolledAt.Should().Be(s_polledAt.UtcDateTime);
        document.LastRetrievedAt.Should().Be(s_retrievedAt.UtcDateTime);
    }

    [Fact]
    public async Task RecordPollFailedAsync_AfterRetrieval_AddsTheFailureTimestampAndKeepsTheRest()
    {
        var sut = CreateSut();

        await sut.RecordPolledAsync(DataType, s_polledAt);
        await sut.RecordRetrievedAsync(DataType, s_retrievedAt);
        await sut.RecordPollFailedAsync(DataType, s_failedAt);

        var document = _collection._items.Should().ContainSingle().Subject;
        document.LastPolledAt.Should().Be(s_polledAt.UtcDateTime);
        document.LastRetrievedAt.Should().Be(s_retrievedAt.UtcDateTime);
        document.LastFailedAt.Should().Be(s_failedAt.UtcDateTime);
    }

    [Fact]
    public async Task RecordPolledAsync_SecondDataType_CreatesASecondDocument()
    {
        var sut = CreateSut();

        await sut.RecordPolledAsync(DataType, s_polledAt);
        await sut.RecordPolledAsync("ITACH", s_retrievedAt);

        _collection._items.Select(x => x.Id).Should().BeEquivalentTo(DataType, "ITACH");
    }

    [Fact]
    public async Task GetAllAsync_ReturnsEveryDataType()
    {
        var sut = CreateSut();

        await sut.RecordPolledAsync(DataType, s_polledAt);
        await sut.RecordPolledAsync("ITACH", s_retrievedAt);

        var rows = await sut.GetAllAsync();

        rows.Should().HaveCount(2);
    }

    private PollActivityStore CreateSut() => new(_collection.Collection, NullLogger<PollActivityStore>.Instance);
}
