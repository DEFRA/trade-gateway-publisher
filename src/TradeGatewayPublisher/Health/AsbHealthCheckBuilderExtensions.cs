using System.Diagnostics.CodeAnalysis;
using Azure.Messaging.ServiceBus;
using Infrastructure.Health;
using Infrastructure.Messaging;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TradeGatewayPublisher.Health;

[ExcludeFromCodeCoverage]
public static class AsbHealthCheckBuilderExtensions
{
    public static IHealthChecksBuilder AddAsbTopic(
        this IHealthChecksBuilder builder,
        string name,
        Func<IServiceProvider, ServiceBusTopic> publisherFunc,
        HealthStatus? failureStatus = HealthStatus.Unhealthy,
        IEnumerable<string>? tags = null,
        TimeSpan? timeout = null
    )
    {
        builder.Add(
            new HealthCheckRegistration(
                name,
                sp => CreateHealthCheck(sp, publisherFunc(sp)),
                failureStatus,
                tags,
                timeout
            )
        );

        return builder;
    }

    private static AzureServiceBusHealthCheck CreateHealthCheck(
        IServiceProvider serviceProvider,
        ServiceBusTopic subscription
    )
    {
        var serviceBusSender =
            serviceProvider.GetService<IAzureClientFactory<ServiceBusSender>>()
            ?? throw new ArgumentException($"Service not found {nameof(IAzureClientFactory<ServiceBusSender>)}");
        var logger =
            serviceProvider.GetService<ILogger<AzureServiceBusHealthCheck>>()
            ?? throw new ArgumentException($"Service not found {nameof(ILogger<AzureServiceBusHealthCheck>)}");
        return new AzureServiceBusHealthCheck(serviceBusSender, subscription.TopicName, logger);
    }
}
