using System.Diagnostics.CodeAnalysis;
using Infrastructure;
using Infrastructure.Messaging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using TradeGatewayPublisher.Config;

namespace TradeGatewayPublisher.Health;

[ExcludeFromCodeCoverage]
public static class ServiceCollectionExtensions
{
    public static void AddHealth(this IServiceCollection services, IConfiguration configuration)
    {
        var builder = services
            .AddHealthChecks()
            .AddMongoDb(
                provider => provider.GetRequiredService<IMongoDatabase>(),
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            )
            .AddSns(
                "SNS - Intra Internal ",
                sp => sp.GetRequiredService<IOptions<TracesUpdatePublisherOptions>>().Value.IntraInternalTopicArn,
                tags: [WebApplicationExtensions.Extended],
                timeout: TimeSpan.FromSeconds(10)
            )
            .AddSns(
                "SNS - Intra External ",
                sp => sp.GetRequiredService<IOptions<TracesUpdatePublisherOptions>>().Value.IntraTopicArn,
                tags: [WebApplicationExtensions.Extended],
                timeout: TimeSpan.FromSeconds(10)
            )
            .AddSns(
                "SNS - Ched Internal ",
                sp => sp.GetRequiredService<IOptions<TracesUpdatePublisherOptions>>().Value.ChedInternalTopicArn,
                tags: [WebApplicationExtensions.Extended],
                timeout: TimeSpan.FromSeconds(10)
            )
            .AddSns(
                "SNS - Ched External ",
                sp => sp.GetRequiredService<IOptions<TracesUpdatePublisherOptions>>().Value.ChedTopicArn,
                tags: [WebApplicationExtensions.Extended],
                timeout: TimeSpan.FromSeconds(10)
            )
            .AddSns(
                "SNS - ClassificationTreeNode Internal",
                sp =>
                    sp.GetRequiredService<
                        IOptions<TracesUpdatePublisherOptions>
                    >().Value.ClassificationTreeNodeInternalTopicArn,
                tags: [WebApplicationExtensions.Extended],
                timeout: TimeSpan.FromSeconds(10)
            )
            .AddSns(
                "SNS - ClassificationTreeNode External",
                sp =>
                    sp.GetRequiredService<
                        IOptions<TracesUpdatePublisherOptions>
                    >().Value.ClassificationTreeNodeTopicArn,
                tags: [WebApplicationExtensions.Extended],
                timeout: TimeSpan.FromSeconds(10)
            )
            .AddSqs(
                "SQS - Intra Internal",
                sp => sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.IntraQueueUrl,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            )
            .AddSqs(
                "SQS - Ched Internal",
                sp => sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.ChedQueueUrl,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            )
            .AddSqs(
                "SQS - ClassificationTreeNode Internal",
                sp =>
                    sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.ClassificationTreeNodeQueueUrl,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            );

        var tracesUpdateConsumerOptions = configuration
            .GetRequiredSection(TracesUpdateConsumerOptions.SectionName)
            .Get<TracesUpdateConsumerOptions>()!;

        foreach (var intraAsbPublishOption in tracesUpdateConsumerOptions.IntraAsbPublishOptions)
        {
            builder.AddSqs(
                $"SQS - Intra Internal for {intraAsbPublishOption.PublishKey} ASB",
                _ => intraAsbPublishOption.QueueUrlForAsb,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            );
        }

        foreach (var chedAsbPublishOption in tracesUpdateConsumerOptions.ChedAsbPublishOptions)
        {
            builder.AddSqs(
                $"SQS - Ched Internal for {chedAsbPublishOption.PublishKey} ASB",
                _ => chedAsbPublishOption.QueueUrlForAsb,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            );
        }

        foreach (
            var classificationTreeNodeAsbPublishOption in tracesUpdateConsumerOptions.ClassificationTreeNodeAsbPublishOptions
        )
        {
            builder.AddSqs(
                $"SQS - ClassificationTreeNode Internal for {classificationTreeNodeAsbPublishOption.PublishKey} ASB",
                _ => classificationTreeNodeAsbPublishOption.QueueUrlForAsb,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            );
        }

        if (configuration.GetValue<bool>($"FeatureManagement:{FeatureFlags.AzureServiceBusPublishing}"))
        {
            var tracesServiceBusOptions = configuration
                .GetRequiredSection(TracesServiceBusOptions.SectionName)
                .Get<TracesServiceBusOptions>()!;

            foreach (var intraTopic in tracesServiceBusOptions.IntraTopics)
            {
                builder.AddAsbTopic(
                    $"ASB - {intraTopic.PublishKey} Intra",
                    _ => intraTopic,
                    timeout: TimeSpan.FromSeconds(10),
                    tags: [WebApplicationExtensions.Extended]
                );
            }

            foreach (var chedTopic in tracesServiceBusOptions.ChedTopics)
            {
                builder.AddAsbTopic(
                    $"ASB - {chedTopic.PublishKey} Ched",
                    _ => chedTopic,
                    timeout: TimeSpan.FromSeconds(10),
                    tags: [WebApplicationExtensions.Extended]
                );
            }

            foreach (var classificationTreeNodeTopic in tracesServiceBusOptions.ClassificationTreeNodeTopics)
            {
                builder.AddAsbTopic(
                    $"ASB - {classificationTreeNodeTopic.PublishKey} ClassificationTreeNode",
                    _ => classificationTreeNodeTopic,
                    timeout: TimeSpan.FromSeconds(10),
                    tags: [WebApplicationExtensions.Extended]
                );
            }
        }

        builder.AddTracesGateway(timeout: TimeSpan.FromSeconds(10), tags: [WebApplicationExtensions.Extended]);

        builder.AddPolling(timeout: TimeSpan.FromSeconds(10), tags: [WebApplicationExtensions.Extended]);
        builder.AddPublishing(timeout: TimeSpan.FromSeconds(10), tags: [WebApplicationExtensions.Extended]);
    }
}
