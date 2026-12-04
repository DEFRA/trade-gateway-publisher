using Amazon.SQS;
using Amazon.SQS.Model;
using AwesomeAssertions;
using Infrastructure.Activity;
using Infrastructure.Data.Entities;
using Microsoft.Extensions.DependencyInjection;
using Testing;

namespace TradeGatewayPublisher.IntegrationTests.ChedChanges;

[Trait("Category", "IntegrationTest")]
[Collection(NonParallelCollection.Name)]
public class ChedPollingSnsIntegrationTest(IntegrationTestFixture fixture, ITestOutputHelper testOutputHelper)
    : IAsyncLifetime
{
    private readonly string ChedId = $"ched-test-1-aws-{Random.Shared.Next(1, 100000)}";

    private IDisposable? _logCapture;

    [Fact]
    public async Task ChedPollingJobPolls_AndThenPublishesToSns()
    {
        fixture.StartClient();

        var cancellationToken = TestContext.Current.CancellationToken;

        var received = await WaitHelper.WaitUntilAsync(
            () =>
                SnsUtilities
                    .SnsQueueContainsExpectedAsync(
                        fixture.AmazonSqs,
                        fixture.TestChedQueueUrl,
                        ChedId,
                        testOutputHelper,
                        cancellationToken
                    )
                    .GetAwaiter()
                    .GetResult(),
            TimeSpan.FromSeconds(120),
            TimeSpan.FromMilliseconds(500),
            cancellationToken
        );

        received.Should().BeTrue("The Ched polling job should have polled Traces and published to SNS within 120s");

        var activityStore = fixture.Factory.Services.GetRequiredService<IPublishActivityStore>();

        var recorded = await WaitHelper.WaitUntilAsync(
            () =>
                activityStore
                    .GetAllAsync(cancellationToken)
                    .GetAwaiter()
                    .GetResult()
                    .Any(x => x is { Id: "trade_gateway_publisher_ched_stream_internal", LastPublishedAt: not null }),
            TimeSpan.FromSeconds(10),
            TimeSpan.FromMilliseconds(250),
            cancellationToken
        );

        recorded.Should().BeTrue("A successful publish should have been recorded");

        var activity = (await activityStore.GetAllAsync(cancellationToken)).Single(x =>
            x.Id == "trade_gateway_publisher_ched_stream_internal"
        );

        activity.Transport.Should().Be(PublishTransport.Sns);
        activity.LastPublishedAt.Should().NotBeNull();
    }

    public async ValueTask InitializeAsync()
    {
        _logCapture = TestOutputHelperSink.Capture(testOutputHelper);

        await WireMockStubber.ResetAsync(fixture.Factory.WireMockBaseUrl);
        await fixture.DeleteDatabaseAsync();
        await fixture.AmazonSqs.PurgeQueueAsync(fixture.TestChedQueueUrl);
        await Task.Delay(TimeSpan.FromSeconds(1));

        await WireMockStubber.StubChedsAsync(fixture.Factory.WireMockBaseUrl, ChedId, CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        _logCapture?.Dispose();
        GC.SuppressFinalize(this);
    }
}
