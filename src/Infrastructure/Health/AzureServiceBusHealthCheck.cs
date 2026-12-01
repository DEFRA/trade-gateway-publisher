using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Health
{
    public class AzureServiceBusHealthCheck(
        IAzureClientFactory<ServiceBusSender> serviceBusSender,
        string topicName,
        ILogger<AzureServiceBusHealthCheck> logger
    ) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default
        )
        {
            try
            {
                var sender = serviceBusSender.CreateClient(topicName);
                using var _ = await sender.CreateMessageBatchAsync(cancellationToken);
                return HealthCheckResult.Healthy();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Healthcheck failed on topic {TopicName}", topicName);
            }

            return new HealthCheckResult(HealthStatus.Unhealthy);
        }
    }
}
