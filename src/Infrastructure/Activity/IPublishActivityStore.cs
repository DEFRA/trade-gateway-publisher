using Infrastructure.Data.Entities;

namespace Infrastructure.Activity;

public interface IPublishActivityStore
{
    Task RecordPublishedAsync(
        PublishTransport transport,
        string topicName,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    Task RecordFailedAsync(
        PublishTransport transport,
        string topicName,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<PublishActivityEntity>> GetAllAsync(CancellationToken cancellationToken = default);
}
