using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using NSubstitute;
using Serilog;
using Serilog.Extensions.Logging;

namespace TradeGatewayPublisher.IntegrationTests;

public sealed class IntegrationTestWebApplicationFactory : WebApplicationFactory<Program>
{
    private const string FlociEndpoint = "http://localhost:4566";
    private const string MongoDatabaseName = "trade-gateway-publisher";
    private const string MongoUri = "mongodb://localhost:27017";
    public string WireMockBaseUrl = "http://localhost:8088";

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(config =>
        {
            config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Scheduler:Jobs:TracesIntraChangesJob:Cron"] = "10/10 * * * * *",
                    //// ["Scheduler:Jobs:TracesIntraChangesJob:Disabled"] = "true",

                    ["Scheduler:Jobs:TracesChedChangesJob:Cron"] = "5/10 * * * * *",

                    ["Scheduler:Jobs:TracesClassificationTreeNodeChangesJob:Cron"] = "1/10 * * * * *",

                    // The tests run against a local Mongo running via Docker
                    ["Mongo:DatabaseUri"] = MongoUri,
                    ["Mongo:DatabaseName"] = MongoDatabaseName,

                    // The tests run against a local Floci AWS emulator running via Docker
                    ["USE_FLOCI"] = "true",
                    ["AWS_ACCESS_KEY_ID"] = "test",
                    ["AWS_SECRET_ACCESS_KEY"] = "test",
                    ["AWS_REGION"] = "eu-west-2",
                    ["SNS_ENDPOINT"] = FlociEndpoint,
                    ["SQS_ENDPOINT"] = FlociEndpoint,

                    // These are the topics and queues configured in ./compose/floci/ready.d/10.setup.sh
                    ["TracesUpdatePublisher:IntraInternalTopicArn"] =
                        "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_intra_stream_internal.fifo",
                    ["TracesUpdatePublisher:IntraTopicArn"] =
                        "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_intra_updates.fifo",
                    ["TracesUpdatePublisher:ChedInternalTopicArn"] =
                        "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_ched_stream_internal.fifo",
                    ["TracesUpdatePublisher:ChedTopicArn"] =
                        "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_ched_updates.fifo",
                    ["TracesUpdatePublisher:ClassificationTreeNodeInternalTopicArn"] =
                        "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_refdata_stream_internal.fifo",
                    ["TracesUpdatePublisher:ClassificationTreeNodeTopicArn"] =
                        "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_refdata_updates.fifo",

                    ["TracesUpdatePublisher:ClassificationTreeIds:0"] = "cheda",

                    ["TracesUpdatePublisher:ReferenceDataCompressionThresholdBytes"] = (128 * 1024).ToString(),

                    ["TracesUpdateConsumer:IntraQueueUrl"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_intra_stream_internal_publisher.fifo",
                    ["TracesUpdateConsumer:ChedQueueUrl"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_ched_stream_internal_publisher.fifo",
                    ["TracesUpdateConsumer:ClassificationTreeNodeQueueUrl"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_refdata_stream_internal_publisher.fifo",

                    ["TracesUpdateConsumer:IntraAsbPublishOptions:0:PublishKey"] = "MDM",
                    ["TracesUpdateConsumer:IntraAsbPublishOptions:0:QueueUrlForAsb"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_intra_stream_internal_asb_publisher.fifo",

                    ["TracesUpdateConsumer:IntraAsbPublishOptions:1:PublishKey"] = "Test",
                    ["TracesUpdateConsumer:IntraAsbPublishOptions:1:QueueUrlForAsb"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_intra_stream_internal_asb_publisher-2.fifo",

                    ["TracesUpdateConsumer:IntraAsbPublishOptions:2:PublishKey"] = "Test2",
                    ["TracesUpdateConsumer:IntraAsbPublishOptions:2:QueueUrlForAsb"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_intra_stream_internal_asb_publisher-3.fifo",

                    ["TracesUpdateConsumer:ChedAsbPublishOptions:0:PublishKey"] = "MDM",
                    ["TracesUpdateConsumer:ChedAsbPublishOptions:0:QueueUrlForAsb"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_ched_stream_internal_asb_publisher.fifo",

                    ["TracesUpdateConsumer:ChedAsbPublishOptions:1:PublishKey"] = "Test",
                    ["TracesUpdateConsumer:ChedAsbPublishOptions:1:QueueUrlForAsb"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_ched_stream_internal_asb_publisher-2.fifo",

                    ["TracesUpdateConsumer:ChedAsbPublishOptions:2:PublishKey"] = "Test2",
                    ["TracesUpdateConsumer:ChedAsbPublishOptions:2:QueueUrlForAsb"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_ched_stream_internal_asb_publisher-3.fifo",

                    ["TracesUpdateConsumer:ClassificationTreeNodeAsbPublishOptions:0:PublishKey"] = "MDM",
                    ["TracesUpdateConsumer:ClassificationTreeNodeAsbPublishOptions:0:QueueUrlForAsb"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_refdata_stream_internal_asb_publisher.fifo",

                    ["TracesUpdateConsumer:ClassificationTreeNodeAsbPublishOptions:1:PublishKey"] = "Test",
                    ["TracesUpdateConsumer:ClassificationTreeNodeAsbPublishOptions:1:QueueUrlForAsb"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_refdata_stream_internal_asb_publisher-2.fifo",

                    ["TracesUpdateConsumer:ClassificationTreeNodeAsbPublishOptions:2:PublishKey"] = "Test2",
                    ["TracesUpdateConsumer:ClassificationTreeNodeAsbPublishOptions:2:QueueUrlForAsb"] =
                        $"{FlociEndpoint}/000000000000/trade_gateway_publisher_refdata_stream_internal_asb_publisher-3.fifo",

                    // Traces Service Bus (development emulator) - required for ASB publisher/consumer options
                    ["TracesServiceBus:AsbConnections:0:ConnectionKey"] = "MDM",
                    ["TracesServiceBus:AsbConnections:0:ConnectionString"] =
                        "Endpoint=sb://localhost:5672;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;",

                    ["TracesServiceBus:ChedTopics:0:PublishKey"] = "MDM",
                    ["TracesServiceBus:ChedTopics:0:ConnectionKey"] = "MDM",
                    ["TracesServiceBus:ChedTopics:0:TopicName"] = "trade-gateway-publisher-ched",
                    ["TracesServiceBus:ChedTopics:1:PublishKey"] = "Test",
                    ["TracesServiceBus:ChedTopics:1:ConnectionKey"] = "MDM",
                    ["TracesServiceBus:ChedTopics:1:TopicName"] = "trade-gateway-publisher-ched-2",
                    ["TracesServiceBus:ChedTopics:2:PublishKey"] = "Test2",
                    ["TracesServiceBus:ChedTopics:2:ConnectionKey"] = "MDM",
                    // This Topic intentionally does not exist to test failures in one consumer publish not affecting other consumer publish
                    ["TracesServiceBus:ChedTopics:2:TopicName"] = "trade-gateway-publisher-ched-3",

                    ["TracesServiceBus:IntraTopics:0:PublishKey"] = "MDM",
                    ["TracesServiceBus:IntraTopics:0:ConnectionKey"] = "MDM",
                    ["TracesServiceBus:IntraTopics:0:TopicName"] = "trade-gateway-publisher-intra",
                    ["TracesServiceBus:IntraTopics:1:PublishKey"] = "Test",
                    ["TracesServiceBus:IntraTopics:1:ConnectionKey"] = "MDM",
                    ["TracesServiceBus:IntraTopics:1:TopicName"] = "trade-gateway-publisher-intra-2",
                    ["TracesServiceBus:IntraTopics:2:PublishKey"] = "Test2",
                    ["TracesServiceBus:IntraTopics:2:ConnectionKey"] = "MDM",
                    // This Topic intentionally does not exist to test failures in one consumer publish not affecting other consumer publish
                    ["TracesServiceBus:IntraTopics:2:TopicName"] = "trade-gateway-publisher-intra-3",

                    ["TracesServiceBus:ClassificationTreeNodeTopics:0:PublishKey"] = "MDM",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:0:ConnectionKey"] = "MDM",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:0:TopicName"] = "trade-gateway-publisher-refdata",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:0:MessageTtl"] = "604800",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:1:PublishKey"] = "Test",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:1:ConnectionKey"] = "MDM",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:1:TopicName"] = "trade-gateway-publisher-refdata-2",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:1:MessageTtl"] = "604800",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:2:PublishKey"] = "Test2",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:2:ConnectionKey"] = "MDM",
                    // This Topic intentionally does not exist to test failures in one consumer publish not affecting other consumer publish
                    ["TracesServiceBus:ClassificationTreeNodeTopics:2:TopicName"] = "trade-gateway-publisher-refdata-3",
                    ["TracesServiceBus:ClassificationTreeNodeTopics:2:MessageTtl"] = "604800",

                    // The tests run against a local WireMock container emulating the Traces Gateway
                    ["TracesGateway:BaseUrl"] = WireMockBaseUrl,

                    // Enable debug logging for tests to capture startup/runtime details
                    ["Serilog:MinimumLevel:Default"] = "Debug",
                }
            );
        });

        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureServices(services =>
        {
            // Floci does not implement the STS GetWebIdentityToken operation that the real
            // StsAuthDelegatingHandler relies on, so stub the STS client to return a fake token.
            // Without this, every Traces Gateway request throws before it is sent.
            var sts = Substitute.For<IAmazonSecurityTokenService>();
            sts.GetWebIdentityTokenAsync(Arg.Any<GetWebIdentityTokenRequest>(), Arg.Any<CancellationToken>())
                .Returns(
                    new GetWebIdentityTokenResponse
                    {
                        WebIdentityToken = "integration-test-token",
                        Expiration = DateTime.UtcNow.AddHours(1),
                    }
                );

            services.RemoveAll<IAmazonSecurityTokenService>();
            services.AddSingleton(sts);

            // Route the app's Serilog output to the console (as configured) and to whichever test
            // is currently running - see TestOutputHelperSink. This factory is shared across the
            // whole test collection (IntegrationTestFixture), so the target test isn't known here.
            services.Replace(
                ServiceDescriptor.Singleton<ILoggerFactory>(sp =>
                {
                    var logger = new LoggerConfiguration()
                        .ReadFrom.Configuration(sp.GetRequiredService<IConfiguration>())
                        .Enrich.FromLogContext()
                        .WriteTo.TestOutputHelper()
                        .CreateLogger();

                    return new SerilogLoggerFactory(logger, dispose: true);
                })
            );

            services.AddSingleton(sp =>
                sp.GetRequiredService<IMongoDatabase>()
                    .GetCollection<Infrastructure.Data.Entities.LeaseEntity>("leases")
            );
            services.AddSingleton(sp =>
                sp.GetRequiredService<IMongoDatabase>()
                    .GetCollection<Infrastructure.Data.Entities.JobWatermarkEntity>("job_watermarks")
            );
        });
    }
}
