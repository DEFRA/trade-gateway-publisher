using System.Diagnostics.CodeAnalysis;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TradeGatewayPublisher.Health;

[ExcludeFromCodeCoverage]
public class PollingHealthCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        using var scope = scopeFactory.CreateScope();

        var rows = await scope.ServiceProvider.GetRequiredService<IPollActivityStore>().GetAllAsync(cancellationToken);

        return HealthCheckResult.Healthy(
            data: rows.ToDictionary(
                row => row.Id,
                object (row) =>
                    new PollingActivityView(row.LastPolledAt, row.LastRetrievedAt, row.LastFailedAt, row.Topics)
            )
        );
    }

    public sealed record PollingActivityView(
        DateTime? LastPolledAt,
        DateTime? LastRetrievedAt,
        DateTime? LastFailedAt,
        Dictionary<string, TopicActivity> Topics
    );
}
