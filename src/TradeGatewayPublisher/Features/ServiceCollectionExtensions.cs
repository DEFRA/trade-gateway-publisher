using System.Diagnostics.CodeAnalysis;
using Defra.TradeImports.Messaging.Extensions;
using TradeGatewayPublisher.Config;
using TradeGatewayPublisher.Features.ChedChanges;
using TradeGatewayPublisher.Features.ClassificationTreeNodeChanges;
using TradeGatewayPublisher.Features.IntraChanges;

namespace TradeGatewayPublisher.Features;

[ExcludeFromCodeCoverage]
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAsbPublishingConsumers(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var tracesUpdateConsumerOptions = configuration
            .GetRequiredSection(TracesUpdateConsumerOptions.SectionName)
            .Get<TracesUpdateConsumerOptions>()!;

        foreach (var asbRecipient in tracesUpdateConsumerOptions.IntraAsbPublishOptions)
        {
            services.AddConsumer<AsbIntraUpdateConsumer>(_ => asbRecipient.QueueUrlForAsb);
        }

        foreach (var asbRecipient in tracesUpdateConsumerOptions.ChedAsbPublishOptions)
        {
            services.AddConsumer<AsbChedUpdateConsumer>(_ => asbRecipient.QueueUrlForAsb);
        }

        foreach (var asbRecipient in tracesUpdateConsumerOptions.ClassificationTreeNodeAsbPublishOptions)
        {
            services.AddConsumer<AsbClassificationTreeNodeUpdateConsumer>(_ => asbRecipient.QueueUrlForAsb);
        }

        return services;
    }
}
