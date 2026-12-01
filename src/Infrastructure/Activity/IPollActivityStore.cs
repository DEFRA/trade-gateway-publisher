using Infrastructure.Data.Entities;

namespace Infrastructure.Activity;

public interface IPollActivityStore
{
    Task RecordPolledAsync(string dataType, DateTimeOffset at, CancellationToken cancellationToken = default);

    Task RecordRetrievedAsync(string dataType, DateTimeOffset at, CancellationToken cancellationToken = default);

    Task RecordPollFailedAsync(string dataType, DateTimeOffset at, CancellationToken cancellationToken = default);

    Task RecordPublishedAsync(
        string dataType,
        string topicName,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    Task RecordPublishFailedAsync(
        string dataType,
        string topicName,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<PollActivityEntity>> GetAllAsync(CancellationToken cancellationToken = default);
}
