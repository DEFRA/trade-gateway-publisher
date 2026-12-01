using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Data.Entities;

public sealed class PublishActivityEntity : IDataEntity
{
    [BsonId]
    public required string Id { get; set; }

    public required PublishTransport Transport { get; set; }

    public DateTime? LastPublishedAt { get; set; }

    public DateTime? LastFailedAt { get; set; }
}

public enum PublishTransport
{
    Sns,
    Asb,
}
