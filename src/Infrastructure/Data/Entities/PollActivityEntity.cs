using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Data.Entities;

public sealed class PollActivityEntity : IDataEntity
{
    [BsonId]
    public required string Id { get; set; }

    public DateTime? LastPolledAt { get; set; }

    public DateTime? LastRetrievedAt { get; set; }

    public DateTime? LastFailedAt { get; set; }
}
