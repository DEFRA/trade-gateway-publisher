using System.Diagnostics.CodeAnalysis;
using Infrastructure.Activity;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TradeGatewayPublisher.Health;

[ExcludeFromCodeCoverage]
public class PublishingHealthCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        using var scope = scopeFactory.CreateScope();

        var rows = await scope
            .ServiceProvider.GetRequiredService<IPublishActivityStore>()
            .GetAllAsync(cancellationToken);

        return HealthCheckResult.Healthy(
            data: rows.ToDictionary(
                row => $"{row.Transport.ToString().ToLowerInvariant()}.{row.Id}",
                object (row) => new PublishActivityView(row.LastPublishedAt, row.LastFailedAt)
            )
        );
    }

    public sealed record PublishActivityView(DateTime? LastPublishedAt, DateTime? LastFailedAt);
}
