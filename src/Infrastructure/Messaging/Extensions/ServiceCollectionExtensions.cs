using System.Diagnostics.CodeAnalysis;
using System.Net;
using Amazon.SecurityToken;
using Azure.Core;
using Azure.Messaging.ServiceBus;
using Infrastructure.Messaging.Authentication;
using Infrastructure.Messaging.Publishing;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Messaging.Extensions;

[ExcludeFromCodeCoverage]
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddServiceBusMessaging(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddOptions<CdpOptions>().Bind(configuration);

        services.AddTradeGatewayServiceBus(configuration);

        return services;
    }

    internal static IServiceCollection AddTradeGatewayServiceBus(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        if (configuration.FeatureIsEnabled(FeatureFlags.AzureServiceBusPublishing))
        {
            services.AddSingleton<IAsbPublisher, AsbPublisher>();

            var tracesServiceBusOptions = configuration
                .GetRequiredSection(TracesServiceBusOptions.SectionName)
                .Get<TracesServiceBusOptions>()!;

            var useSharedServiceBusKey = configuration.FeatureIsEnabled(FeatureFlags.UseSharedAccessKeyForServiceBus);

            if (!useSharedServiceBusKey)
            {
                RegisterEntraServices(services, tracesServiceBusOptions);
            }

            services.AddAzureClients(azureBuilder =>
                ConfigureAzureClients(azureBuilder, tracesServiceBusOptions, useSharedServiceBusKey)
            );
        }
        else
        {
            services.AddSingleton<IAsbPublisher, NullAsbPublisher>();
        }

        return services;
    }

    private static void RegisterEntraServices(
        IServiceCollection services,
        TracesServiceBusOptions tracesServiceBusOptions
    )
    {
        RegisterEntraOptions(services, tracesServiceBusOptions);

        services.AddSingleton<IAmazonSecurityTokenService>(sp => new AmazonSecurityTokenServiceClient());

        services.AddHttpClient();
        // Factory for creating ClientAssertionCredential (used by EntraTokenProvider)
        services.AddSingleton<IClientAssertionCredentialFactory, ClientAssertionCredentialFactory>();

        foreach (var connectionKey in tracesServiceBusOptions.AsbConnections.Select(conn => conn.ConnectionKey))
        {
            services.AddKeyedSingleton<IEntraTokenProvider, EntraTokenProvider>(
                connectionKey,
                (sp, key) =>
                    new(
                        sp.GetRequiredKeyedService<IOptions<EntraOptions>>(key),
                        sp.GetRequiredService<ILogger<EntraTokenProvider>>(),
                        sp.GetRequiredService<IAmazonSecurityTokenService>(),
                        sp.GetRequiredService<IClientAssertionCredentialFactory>()
                    )
            );
            services.AddKeyedSingleton<TokenCredential, EntraTokenCredential>(
                connectionKey,
                (sp, key) =>
                    new(
                        sp.GetRequiredKeyedService<IEntraTokenProvider>(key),
                        sp.GetRequiredService<ILogger<EntraTokenCredential>>()
                    )
            );
        }
    }

    private static void RegisterEntraOptions(
        IServiceCollection services,
        TracesServiceBusOptions tracesServiceBusOptions
    )
    {
        foreach (var asbConnection in tracesServiceBusOptions.AsbConnections)
        {
            var entraOpts =
                asbConnection.EntraOptions
                ?? throw new InvalidOperationException(
                    "TracesServiceBus:Connections:EntraOptions must be configured when using Entra authentication"
                );

            services.AddKeyedSingleton(asbConnection.ConnectionKey, Options.Create(entraOpts));
        }
    }

    private static void ConfigureAzureClients(
        AzureClientFactoryBuilder azureBuilder,
        TracesServiceBusOptions tracesServiceBusOptions,
        bool useSharedServiceBusKey
    )
    {
        PublishTopic[] topics =
        [
            .. tracesServiceBusOptions.ChedTopics,
            .. tracesServiceBusOptions.IntraTopics,
            .. tracesServiceBusOptions.ClassificationTreeNodeTopics,
        ];
        foreach (var topic in topics)
        {
            var asbConnection = tracesServiceBusOptions.AsbConnections.First(connection =>
                connection.ConnectionKey == topic.ConnectionKey
            );

            azureBuilder
                .AddClient<ServiceBusClient, ServiceBusClientOptions>(
                    (_, _, provider) => CreateServiceBusClient(provider, asbConnection, useSharedServiceBusKey)
                )
                .WithName(topic.TopicName);

            azureBuilder
                .AddClient<ServiceBusSender, ServiceBusClientOptions>(
                    (_, _, provider) =>
                    {
                        var clientFactory = provider.GetRequiredService<IAzureClientFactory<ServiceBusClient>>();
                        var client = clientFactory.CreateClient(topic.TopicName);
                        return client.CreateSender(topic.TopicName);
                    }
                )
                .WithName(topic.TopicName);
        }
    }

    private static ServiceBusClient CreateServiceBusClient(
        IServiceProvider provider,
        AsbConnection asbConnection,
        bool useSharedServiceBusKey
    )
    {
        var env = provider.GetRequiredService<IHostEnvironment>();

        // Optionally use the connection string (development only)
        if (useSharedServiceBusKey)
        {
            if (!env.IsDevelopment())
                throw new InvalidOperationException(
                    "UseSharedAccessKey is only supported for Development environments."
                );

            if (string.IsNullOrEmpty(asbConnection.ConnectionString))
                throw new InvalidOperationException(
                    "TracesServiceBus:Connections:ConnectionString must be configured when using shared access key."
                );

            return new ServiceBusClient(asbConnection.ConnectionString);
        }

        // Use TokenCredential (Entra) in non-dev or when feature disabled
        var credential = provider.GetRequiredKeyedService<TokenCredential>(asbConnection.ConnectionKey);
        var clientOptions = new ServiceBusClientOptions();

        if (provider.GetRequiredService<IOptions<CdpOptions>>().Value.IsProxyEnabled)
        {
            clientOptions.TransportType = ServiceBusTransportType.AmqpWebSockets;
            clientOptions.WebProxy = provider.GetRequiredService<IWebProxy>();
        }

        var fullyQualifiedNamespace =
            asbConnection.EntraOptions?.Namespace
            ?? throw new InvalidOperationException(
                "Entra namespace must be configured in TracesServiceBus:Connections:EntraOptions:Namespace when using Entra authentication"
            );

        return new ServiceBusClient(fullyQualifiedNamespace, credential, clientOptions);
    }
}
