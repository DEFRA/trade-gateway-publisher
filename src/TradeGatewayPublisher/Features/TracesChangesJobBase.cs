using System.Text.Json;
using Defra.TradeImports.Messaging.Publishing;
using Infrastructure;
using Infrastructure.Activity;
using Infrastructure.Scheduler;
using Refit;

namespace TradeGatewayPublisher.Features;

public readonly record struct TracesChangesPage<TItem>(IEnumerable<TItem> Items, bool HasMore);

public abstract class TracesChangesJobBase<TItem>(
    ISnsPublisher snsPublisher,
    IPollActivityStore activityStore,
    ILogger logger
) : ICronJob
{
    private const int PageSize = 100;

    public abstract string Name { get; }

    protected abstract string SourceTag { get; }

    protected virtual string? DataType => null;

    protected abstract string GetTopicArn();

    protected abstract string GetId(TItem item);

    protected abstract Task<TracesChangesPage<TItem>> FetchPageAsync(
        DateTimeOffset watermark,
        DateTimeOffset now,
        int pageSize,
        int offset,
        CancellationToken cancellationToken
    );

    public async Task ExecuteAsync(JobContext context, CancellationToken cancellationToken)
    {
        var watermark = context.GetRequired<WatermarkContext>();
        var hasMoreUpdates = true;
        var offset = 0;
        var changesFoundCount = 0;
        var publishedTopics = new HashSet<string>(StringComparer.Ordinal);

        do
        {
            try
            {
                TracesChangesPage<TItem> page;

                try
                {
                    page = await FetchPageAsync(
                        watermark.Watermark,
                        watermark.Now,
                        PageSize,
                        offset,
                        cancellationToken
                    );
                }
                catch (Exception) when (DataType is not null)
                {
                    await activityStore.RecordPollFailedAsync(DataType, watermark.Now, cancellationToken);
                    throw;
                }

                var topicArn = GetTopicArn();

                foreach (var update in page.Items)
                {
                    // Publish each update to SNS - this could prob become a batch
                    try
                    {
                        await snsPublisher.PublishAsync(
                            topicArn,
                            update.ToJson(),
                            cancellationToken: cancellationToken,
                            duplicationId: GetId(update)
                        );
                    }
                    catch (Exception) when (DataType is not null)
                    {
                        await activityStore.RecordPublishFailedAsync(
                            DataType,
                            topicArn,
                            watermark.Now,
                            cancellationToken
                        );
                        throw;
                    }

                    if (DataType is not null && publishedTopics.Add(topicArn))
                        await activityStore.RecordPublishedAsync(DataType, topicArn, watermark.Now, cancellationToken);

                    logger.LogInformation("Published {Source} {Id} to {Topic}", SourceTag, GetId(update), topicArn);
                    changesFoundCount++;
                }

                hasMoreUpdates = page.HasMore;
            }
#pragma warning disable S2139
            catch (ValidationApiException e)
#pragma warning restore S2139
            {
                logger.LogWarning(e, "{Job} failed validation - {Data}", Name, JsonSerializer.Serialize(e.Content));
                throw;
            }

            if (hasMoreUpdates)
                offset += PageSize;
        } while (hasMoreUpdates);

        if (DataType is not null)
        {
            await activityStore.RecordPolledAsync(DataType, watermark.Now, cancellationToken);

            if (changesFoundCount > 0)
                await activityStore.RecordRetrievedAsync(DataType, watermark.Now, cancellationToken);
        }

        logger.LogInformation("{Job} completed. {Count} Changes found", Name, changesFoundCount);
    }
}
