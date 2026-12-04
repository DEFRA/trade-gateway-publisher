using System.Diagnostics.CodeAnalysis;
using Defra.TradeImports.EmfExporter;
using Defra.TradeImports.Messaging.Extensions;
using Defra.TradeImports.Messaging.Publishing;
using Defra.TradeImports.Tracing;
using Infrastructure;
using Infrastructure.Activity;
using Infrastructure.Data.Extensions;
using Infrastructure.Messaging;
using Infrastructure.Messaging.Extensions;
using Infrastructure.Scheduler;
using Infrastructure.Scheduler.Extensions;
using Microsoft.Extensions.Options;
using Serilog;
using Trade.Gateway.Api.Client.Extensions;
using TradeGatewayPublisher.Config;
using TradeGatewayPublisher.Endpoints;
using TradeGatewayPublisher.Features.ChedChanges;
using TradeGatewayPublisher.Features.ClassificationTreeNodeChanges;
using TradeGatewayPublisher.Features.IntraChanges;
using TradeGatewayPublisher.Health;
using TradeGatewayPublisher.Jobs.Middleware;
using TradeGatewayPublisher.Messaging;
using TradeGatewayPublisher.Utils;
using TradeGatewayPublisher.Utils.Http;
using TradeGatewayPublisher.Utils.Logging;

var app = BuildApp(args);
await app.RunAsync();

[ExcludeFromCodeCoverage]
static WebApplication BuildApp(string[] args)
{
    var builder = WebApplication.CreateBuilder(args);
    ConfigureHost(builder);
    ConfigureServices(builder);

    var app = builder.Build();

    ConfigureMiddleware(app);
    ConfigureEndpoints(app);
    app.UseEmfExporter(MetricNames.MeterName);

    return app;
}

[ExcludeFromCodeCoverage]
static void ConfigureHost(WebApplicationBuilder builder)
{
    builder.Host.UseSerilog(CdpLogging.Configuration);
}

[ExcludeFromCodeCoverage]
static void ConfigureServices(WebApplicationBuilder builder)
{
    var services = builder.Services;
    var configuration = builder.Configuration;

    // Trust material must be loaded before anything creates outbound connections.
    services.LoadCustomTrustStoreFromEnvironment();

    services.AddProblemDetails();
    services.AddValidation();
    services
        .AddTracesGatewayApiClients(configuration)
        .WithSts()
        .WithLogging()
        .WithAcceptLanguage()
        .WithTracing(sp =>
        {
            var traceContextAccessor = sp.GetRequiredService<ITraceContextAccessor>();
            return traceContextAccessor.Context?.TraceId ?? Guid.CreateVersion7().ToString("N");
        });
    services.AddMessaging(configuration);

    services.AddServiceBusMessaging(configuration);

    services.AddConsumer<IntraUpdateConsumer>(sp =>
        sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.IntraQueueUrl
    );

    services.AddConsumer<ChedUpdateConsumer>(sp =>
        sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.ChedQueueUrl
    );

    services.AddConsumer<ClassificationTreeNodeUpdateConsumer>(sp =>
        sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.ClassificationTreeNodeQueueUrl
    );

    services.AddConsumer<AsbIntraUpdateConsumer>(sp =>
        sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.IntraQueueUrlForAsb
    );

    services.AddConsumer<AsbChedUpdateConsumer>(sp =>
        sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.ChedQueueUrlForAsb
    );

    services.AddConsumer<AsbClassificationTreeNodeUpdateConsumer>(sp =>
        sp.GetRequiredService<IOptions<TracesUpdateConsumerOptions>>().Value.ClassificationTreeNodeQueueUrlForAsb
    );

    services.AddHttpContextAccessor();
    services.AddTraceContextAccessor(configuration);

    services.AddHttpProxyClients();

    ConfigureHeaderPropagation(services, configuration);
    ConfigureAppServices(services, configuration);

    services.AddHealth(configuration);
}

[ExcludeFromCodeCoverage]
static void ConfigureHeaderPropagation(IServiceCollection services, IConfiguration configuration)
{
    var traceHeader = configuration.GetValue<string>("TraceHeader");

    services.AddHeaderPropagation(options =>
    {
        if (!string.IsNullOrWhiteSpace(traceHeader))
        {
            options.Headers.Add(traceHeader);
        }
    });
}

[ExcludeFromCodeCoverage]
static void ConfigureAppServices(IServiceCollection services, IConfiguration configuration)
{
    services
        .AddOptions<TracesUpdatePublisherOptions>()
        .Bind(configuration.GetSection(TracesUpdatePublisherOptions.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();
    services
        .AddOptions<TracesUpdateConsumerOptions>()
        .Bind(configuration.GetSection(TracesUpdateConsumerOptions.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();

    services.AddSingleton<IPollActivityStore, PollActivityStore>();
    services.AddSingleton<IPublishActivityStore, PublishActivityStore>();
    services.AddSingleton<IPublishMiddleware, PublishActivityMiddleware>();
    services.AddScoped<IJobMiddleware, JobLeaseMiddleware>();
    services.AddScoped<IJobMiddleware, JobRetryMiddleware>();
    services.AddScoped<IJobMiddleware, JobMetricsMiddleware>();
    services.AddScoped<IJobMiddleware, JobWatermarkMiddleware>();
    services.AddScheduler(configuration);
    services.AddDbContext(configuration);
    services.AddSingleton<ICronJob, TracesIntraChangesJob>();
    services.AddSingleton<ICronJob, TracesChedChangesJob>();
    services.AddSingleton<ICronJob, TracesClassificationTreeNodeChangesJob>();

    services
        .AddOptions<TracesServiceBusOptions>()
        .Bind(configuration.GetSection(TracesServiceBusOptions.SectionName))
        .ValidateOnStart();
}

[ExcludeFromCodeCoverage]
static void ConfigureMiddleware(WebApplication app)
{
    app.UseSerilogRequestLogging();

    app.UseHeaderPropagation();

    app.MapEndpoints();
}

[ExcludeFromCodeCoverage]
static void ConfigureEndpoints(WebApplication app)
{
    app.MapHealth();
}
