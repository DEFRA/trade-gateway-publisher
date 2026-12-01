using Infrastructure.Data.Entities;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Infrastructure.Activity;

public sealed class PublishActivityStore(
    IMongoCollection<PublishActivityEntity> collection,
    ILogger<PublishActivityStore> logger
) : IPublishActivityStore
{
    public Task RecordPublishedAsync(
        PublishTransport transport,
        string topicName,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) => SetAsync(transport, topicName, "lastPublishedAt", at, cancellationToken);

    public Task RecordFailedAsync(
        PublishTransport transport,
        string topicName,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) => SetAsync(transport, topicName, "lastFailedAt", at, cancellationToken);

    public async Task<IReadOnlyList<PublishActivityEntity>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        using var cursor = await collection.FindAsync(
            Builders<PublishActivityEntity>.Filter.Empty,
            cancellationToken: cancellationToken
        );

        return await cursor.ToListAsync(cancellationToken);
    }

    private async Task SetAsync(
        PublishTransport transport,
        string topicName,
        string field,
        DateTimeOffset at,
        CancellationToken cancellationToken
    )
    {
        var key = TopicKey(topicName);

        await collection.UpdateOneAsync(
            x => x.Id == key,
            Builders<PublishActivityEntity>.Update.Set("transport", transport).Set(field, at.UtcDateTime),
            new UpdateOptions { IsUpsert = true },
            cancellationToken
        );

        logger.LogInformation("Updated {Field} for {Topic} with timestamp {At}", field, key, at);
    }

    // Strips out the ARN and .fifo off the end if present
    private static string TopicKey(string topicName)
    {
        var name = topicName[(topicName.LastIndexOf(':') + 1)..];

        return name.EndsWith(".fifo") ? name[..^5] : name;
    }
}
