using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using NSubstitute;
using Serilog;
using Serilog.Extensions.Logging;

namespace TradeGatewayPublisher.IntegrationTests;

public sealed class IntegrationTestWebApplicationFactory() : WebApplicationFactory<Program>
{
    private const string FlociEndpoint = "http://localhost:4566";
    private const string MongoDatabaseName = "trade-gateway-publisher";
    private const string MongoUri = "mongodb://localhost:27017";
    public string WireMockBaseUrl { get; } = "http://localhost:8088";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration(
            (_, config) =>
            {
                config.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Scheduler:Jobs:TracesIntraChangesJob:Cron"] = "10/10 * * * * *",
                        //// ["Scheduler:Jobs:TracesIntraChangesJob:Disabled"] = "true",

                        ["Scheduler:Jobs:TracesChedChangesJob:Cron"] = "5/10 * * * * *",

                        ["Scheduler:Jobs:TracesDocomChangesJob:Cron"] = "3/10 * * * * *",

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
                        ["TracesUpdatePublisher:DocomInternalTopicArn"] =
                            "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_docom_stream_internal.fifo",
                        ["TracesUpdatePublisher:DocomTopicArn"] =
                            "arn:aws:sns:eu-west-2:000000000000:trade_gateway_publisher_docom_updates.fifo",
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

                        ["TracesUpdateConsumer:IntraQueueUrlForAsb"] =
                            $"{FlociEndpoint}/000000000000/trade_gateway_publisher_intra_stream_internal_asb_publisher.fifo",
                        ["TracesUpdateConsumer:ChedQueueUrlForAsb"] =
                            $"{FlociEndpoint}/000000000000/trade_gateway_publisher_ched_stream_internal_asb_publisher.fifo",

                        ["TracesUpdateConsumer:DocomQueueUrl"] =
                            $"{FlociEndpoint}/000000000000/trade_gateway_publisher_docom_stream_internal_publisher.fifo",

                        ["TracesUpdateConsumer:ClassificationTreeNodeQueueUrl"] =
                            $"{FlociEndpoint}/000000000000/trade_gateway_publisher_refdata_stream_internal_publisher.fifo",
                        ["TracesUpdateConsumer:ClassificationTreeNodeQueueUrlForAsb"] =
                            $"{FlociEndpoint}/000000000000/trade_gateway_publisher_refdata_stream_internal_asb_publisher.fifo",

                        // Traces Service Bus (development emulator) - required for ASB publisher/consumer options
                        ["TracesServiceBus:ConnectionString"] =
                            "Endpoint=sb://localhost:5672;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;",

                        ["TracesServiceBus:Ched:TopicName"] = "trade-gateway-publisher-ched",
                        ["TracesServiceBus:Intra:TopicName"] = "trade-gateway-publisher-intra",
                        ["TracesServiceBus:ClassificationTreeNode:TopicName"] = "trade-gateway-publisher-refdata",

                        // The tests run against a local WireMock container emulating the Traces Gateway
                        ["TracesGateway:BaseUrl"] = WireMockBaseUrl,

                        // Enable debug logging for tests to capture startup/runtime details
                        ["Serilog:MinimumLevel:Default"] = "Debug",
                    }
                );
            }
        );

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
