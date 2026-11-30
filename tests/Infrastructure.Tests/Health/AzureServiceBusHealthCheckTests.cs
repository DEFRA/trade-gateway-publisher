using AwesomeAssertions;
using Azure.Messaging.ServiceBus;
using Infrastructure.Health;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Infrastructure.Tests.Health;

public class AzureServiceBusHealthCheckTests
{
    private readonly AzureServiceBusHealthCheck _sut;
    private readonly IAzureClientFactory<ServiceBusSender> _factory;
    private readonly ILogger<AzureServiceBusHealthCheck> _logger;

    public AzureServiceBusHealthCheckTests()
    {
        _factory = Substitute.For<IAzureClientFactory<ServiceBusSender>>();
        _logger = Substitute.For<ILogger<AzureServiceBusHealthCheck>>();
        _sut = new AzureServiceBusHealthCheck(_factory, "test-topic", _logger);
    }

    [Fact]
    public async Task CheckHealthAsync_returns_healthy_when_client_created_successfully()
    {
        _factory.CreateClient("test-topic").Returns(Substitute.For<ServiceBusSender>());

        var result = await _sut.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task CheckHealthAsync_returns_unhealthy_when_client_creation_throws()
    {
        _factory.CreateClient("test-topic").Throws(new InvalidOperationException("connection failed"));

        var result = await _sut.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task CheckHealthAsync_logs_error_when_client_creation_throws()
    {
        var exception = new InvalidOperationException("connection failed");
        _factory.CreateClient("test-topic").Throws(exception);

        await _sut.CheckHealthAsync(new HealthCheckContext());

        _logger.ReceivedWithAnyArgs(1).Log<object>(LogLevel.Warning, default, default!, exception, default!);
    }
}
