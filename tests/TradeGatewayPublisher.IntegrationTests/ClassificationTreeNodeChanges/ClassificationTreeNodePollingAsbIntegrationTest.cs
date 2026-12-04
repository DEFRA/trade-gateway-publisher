using AwesomeAssertions;
using Azure.Messaging.ServiceBus;
using Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testing;

namespace TradeGatewayPublisher.IntegrationTests.ClassificationTreeNodeChanges;

[Trait("Category", "IntegrationTest")]
[Collection(NonParallelCollection.Name)]
public class ClassificationTreeNodePollingAsbIntegrationTest(
    IntegrationTestFixture fixture,
    ITestOutputHelper testOutputHelper
) : IAsyncLifetime
{
    private const string Subscription = "trade-gateway-publisher-refdata-test-sub";

    private IDisposable? _logCapture;

    private readonly string NodeId = $"Node-{Random.Shared.Next(1, 100000)}";

    [Fact]
    public async Task ClassificationTreeNodeJobPolls_AndThenPublishesToAsb()
    {
        if (!fixture.ServiceBusIsEnabled)
        {
            // Nothing more to assert for Service Bus in this environment
            testOutputHelper.WriteLine("Service bus not enabled, test not run");
            return;
        }

        fixture.StartClient();

        // If ASB publishing is feature-switched off, skip ASB check
        var config = fixture.Factory.Services.GetRequiredService<IConfiguration>();
        var cancellationToken = TestContext.Current.CancellationToken;

        // Read Service Bus configuration and verify message on the queue subscribed to the topic (emulator)
        var tracesOptions = config.GetSection(TracesServiceBusOptions.SectionName).Get<TracesServiceBusOptions>()!;
        var connectionString = tracesOptions.AsbConnections[0].ConnectionString;
        var topicName = tracesOptions.ClassificationTreeNodeTopics[0].TopicName;

        await using var client = new ServiceBusClient(connectionString);
        // Receive from the topic's subscription (receive from topic-subscription pair)
        var receiver = client.CreateReceiver(
            topicName,
            Subscription,
            new ServiceBusReceiverOptions { ReceiveMode = ServiceBusReceiveMode.PeekLock }
        );

        var receivedOnAsb = await WaitHelper.WaitUntilAsync(
            () =>
                ServiceBusUtilities
                    .ServiceBusQueueContainsExpectedAsync(receiver, NodeId, testOutputHelper, cancellationToken)
                    .GetAwaiter()
                    .GetResult(),
            TimeSpan.FromSeconds(120),
            TimeSpan.FromMilliseconds(500),
            cancellationToken
        );

        receivedOnAsb
            .Should()
            .BeTrue(
                "The Classification Tree Node polling job should have published a message to the Service Bus topic subscription within 120s"
            );
    }

    [Fact]
    public async Task ClassificationTreeNodeJobPublishesExpiringMessageToAsb()
    {
        if (!fixture.ServiceBusIsEnabled)
        {
            testOutputHelper.WriteLine("Service bus not enabled, test not run");
            return;
        }

        fixture.StartClient();

        var config = fixture.Factory.Services.GetRequiredService<IConfiguration>();
        var cancellationToken = TestContext.Current.CancellationToken;

        var tracesOptions = config.GetSection(TracesServiceBusOptions.SectionName).Get<TracesServiceBusOptions>()!;
        var connectionString = tracesOptions.AsbConnections[0].ConnectionString;
        var topicName = tracesOptions.ClassificationTreeNodeTopics[0].TopicName;

        await using var client = new ServiceBusClient(connectionString);
        var receiver = client.CreateReceiver(
            topicName,
            Subscription,
            new ServiceBusReceiverOptions { ReceiveMode = ServiceBusReceiveMode.PeekLock }
        );

        Func<ServiceBusReceivedMessage, bool> messageVerifier = message =>
        {
            var expectedExpiry = DateTime.UtcNow.AddSeconds(
                tracesOptions.ClassificationTreeNodeTopics[0].MessageTtl!.Value
            );
            return message.ExpiresAt <= expectedExpiry;
        };

        var receivedOnAsb = await WaitHelper.WaitUntilAsync(
            () =>
                ServiceBusUtilities
                    .ServiceBusQueueContainsExpectedAsync(
                        receiver,
                        NodeId,
                        testOutputHelper,
                        cancellationToken,
                        true,
                        messageVerifier
                    )
                    .GetAwaiter()
                    .GetResult(),
            TimeSpan.FromSeconds(120),
            TimeSpan.FromMilliseconds(500),
            cancellationToken
        );

        receivedOnAsb
            .Should()
            .BeTrue(
                "The Classification Tree Node polling job should have published an expiring message to the Service Bus topic subscription within 120s"
            );
    }

    [Fact]
    public async Task ClassificationTreeNodeUpdatePublishedToMultipleSqsQueues_ClassificationTreeNodePollingJobPolls_AndThenPublishesToAsbAssociatedToSqs()
    {
        if (!fixture.ServiceBusIsEnabled)
        {
            // Nothing more to assert for Service Bus in this environment
            testOutputHelper.WriteLine("Service bus not enabled, test not run");
            return;
        }

        fixture.StartClient();

        // If ASB publishing is feature-switched off, skip ASB check
        var config = fixture.Factory.Services.GetRequiredService<IConfiguration>();
        var cancellationToken = TestContext.Current.CancellationToken;

        // Read Service Bus configuration and verify message on the queue subscribed to the topic (emulator)
        var tracesOptions = config.GetSection(TracesServiceBusOptions.SectionName).Get<TracesServiceBusOptions>()!;
        var connectionString = tracesOptions.AsbConnections[0].ConnectionString;
        var topicName = tracesOptions.ClassificationTreeNodeTopics[0].TopicName;
        var topicName2 = tracesOptions.ClassificationTreeNodeTopics[1].TopicName;

        var subscription = "trade-gateway-publisher-refdata-test-sub";
        var subscription2 = "trade-gateway-publisher-refdata-test-sub-2";

        await using var client = new ServiceBusClient(connectionString);
        // Receive from the topic's subscription (receive from topic-subscription pair)
        var receiver = client.CreateReceiver(
            topicName,
            subscription,
            new ServiceBusReceiverOptions { ReceiveMode = ServiceBusReceiveMode.PeekLock }
        );
        var receiver2 = client.CreateReceiver(
            topicName2,
            subscription2,
            new ServiceBusReceiverOptions { ReceiveMode = ServiceBusReceiveMode.PeekLock }
        );

        var receivedOnAsb = await WaitHelper.WaitUntilAsync(
            () =>
                ServiceBusUtilities
                    .ServiceBusQueueContainsExpectedAsync(receiver, NodeId, testOutputHelper, cancellationToken)
                    .GetAwaiter()
                    .GetResult(),
            TimeSpan.FromSeconds(120),
            TimeSpan.FromMilliseconds(500),
            cancellationToken
        );

        receivedOnAsb
            .Should()
            .BeTrue(
                "The Classification Tree Node polling job should have published a message to the first Service Bus topic subscription within 120s"
            );

        var receivedOnAsb2 = await WaitHelper.WaitUntilAsync(
            () =>
                ServiceBusUtilities
                    .ServiceBusQueueContainsExpectedAsync(receiver2, NodeId, testOutputHelper, cancellationToken)
                    .GetAwaiter()
                    .GetResult(),
            TimeSpan.FromSeconds(120),
            TimeSpan.FromMilliseconds(500),
            cancellationToken
        );

        receivedOnAsb2
            .Should()
            .BeTrue(
                "The Classification Tree Node polling job should have published a message to the second Service Bus topic subscription within 120s"
            );
    }

    public async ValueTask InitializeAsync()
    {
        _logCapture = TestOutputHelperSink.Capture(testOutputHelper);

        await WireMockStubber.ResetAsync(fixture.Factory.WireMockBaseUrl);
        await WireMockStubber.StubClassificationTreeNodesAsync(
            fixture.Factory.WireMockBaseUrl,
            NodeId,
            "cheda",
            cancellationToken: CancellationToken.None
        );

        await fixture.DeleteDatabaseAsync();
        await fixture.AmazonSqs.PurgeQueueAsync(fixture.TestClassificationTreeNodeQueueUrl);
        await Task.Delay(TimeSpan.FromSeconds(1));
    }

    public async ValueTask DisposeAsync()
    {
        _logCapture?.Dispose();
        GC.SuppressFinalize(this);
    }
}
