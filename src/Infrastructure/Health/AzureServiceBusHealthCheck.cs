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
        public Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = new CancellationToken()
        )
        {
            try
            {
                _ = serviceBusSender.CreateClient(topicName);
                return Task.FromResult(HealthCheckResult.Healthy());
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Healthcheck failed on topic {TopicName}", topicName);
            }

            return Task.FromResult(new HealthCheckResult(HealthStatus.Unhealthy));
        }
    }
}
