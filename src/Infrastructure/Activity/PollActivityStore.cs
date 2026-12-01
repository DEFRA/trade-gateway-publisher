using Infrastructure.Data.Entities;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Infrastructure.Activity;

public sealed class PollActivityStore(
    IMongoCollection<PollActivityEntity> collection,
    ILogger<PollActivityStore> logger
) : IPollActivityStore
{
    public Task RecordPolledAsync(string dataType, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        SetAsync(dataType, "lastPolledAt", at, cancellationToken);

    public Task RecordRetrievedAsync(
        string dataType,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) => SetAsync(dataType, "lastRetrievedAt", at, cancellationToken);

    public Task RecordPollFailedAsync(
        string dataType,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) => SetAsync(dataType, "lastFailedAt", at, cancellationToken);

    public Task RecordPublishedAsync(
        string dataType,
        string topicName,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) => SetAsync(dataType, $"topics.{TopicKey(topicName)}.lastPublishedAt", at, cancellationToken);

    public Task RecordPublishFailedAsync(
        string dataType,
        string topicName,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) => SetAsync(dataType, $"topics.{TopicKey(topicName)}.lastFailedAt", at, cancellationToken);

    public async Task<IReadOnlyList<PollActivityEntity>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        using var cursor = await collection.FindAsync(
            Builders<PollActivityEntity>.Filter.Empty,
            cancellationToken: cancellationToken
        );

        return await cursor.ToListAsync(cancellationToken);
    }

    private async Task SetAsync(string dataType, string path, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await collection.UpdateOneAsync(
            x => x.Id == dataType,
            Builders<PollActivityEntity>.Update.Set(path, at.UtcDateTime),
            new UpdateOptions { IsUpsert = true },
            cancellationToken
        );

        logger.LogInformation("Updated {Path} for {DataType} with timestamp {At}", path, dataType, at);
    }

    // Strips out the ARN and .fifo off the end if present
    private static string TopicKey(string topicName)
    {
        var name = topicName[(topicName.LastIndexOf(':') + 1)..];

        return name.EndsWith(".fifo") ? name[..^5] : name;
    }
}
