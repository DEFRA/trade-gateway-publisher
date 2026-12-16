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
                "SNS - Docom Internal ",
                sp => sp.GetRequiredService<IOptions<TracesUpdatePublisherOptions>>().Value.DocomInternalTopicArn,
                tags: [WebApplicationExtensions.Extended],
                timeout: TimeSpan.FromSeconds(10)
            )
            .AddSns(
                "SNS - Docom External ",
                sp => sp.GetRequiredService<IOptions<TracesUpdatePublisherOptions>>().Value.DocomTopicArn,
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
                sp => sp.GetRequiredService<IOptions<TracesUpdatePublisherOptions>>().Value.ChedInternalTopicArn,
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
                "SQS - Docom Internal",
                sp => sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.DocomQueueUrl,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            )
            .AddSqs(
                "SQS - ClassificationTreeNode Internal",
                sp =>
                    sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.ClassificationTreeNodeQueueUrl,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            )
            .AddSqs(
                "SQS - Intra Internal for ASB",
                sp => sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.IntraQueueUrlForAsb,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            )
            .AddSqs(
                "SQS - Ched Internal for ASB",
                sp => sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.ChedQueueUrlForAsb,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            )
            .AddSqs(
                "SQS - ClassificationTreeNode Internal for ASB",
                sp =>
                    sp.GetRequiredService<
                        IOptions<TracesUpdateConsumerOptions>
                    >().Value.ClassificationTreeNodeQueueUrlForAsb,
                timeout: TimeSpan.FromSeconds(10),
                tags: [WebApplicationExtensions.Extended]
            );

        if (configuration.GetValue<bool>($"FeatureManagement:{FeatureFlags.AzureServiceBusPublishing}"))
        {
            builder
                .AddAsbTopic(
                    "ASB - Ched",
                    sp => sp.GetRequiredService<IOptions<TracesServiceBusOptions>>().Value.Ched,
                    timeout: TimeSpan.FromSeconds(10),
                    tags: [WebApplicationExtensions.Extended]
                )
                .AddAsbTopic(
                    "ASB - Intra",
                    sp => sp.GetRequiredService<IOptions<TracesServiceBusOptions>>().Value.Intra,
                    timeout: TimeSpan.FromSeconds(10),
                    tags: [WebApplicationExtensions.Extended]
                )
                .AddAsbTopic(
                    "ASB - ClassificationTreeNode",
                    sp => sp.GetRequiredService<IOptions<TracesServiceBusOptions>>().Value.ClassificationTreeNode,
                    timeout: TimeSpan.FromSeconds(10),
                    tags: [WebApplicationExtensions.Extended]
                );
        }

        builder.AddTracesGateway(timeout: TimeSpan.FromSeconds(10), tags: [WebApplicationExtensions.Extended]);
    }
}
