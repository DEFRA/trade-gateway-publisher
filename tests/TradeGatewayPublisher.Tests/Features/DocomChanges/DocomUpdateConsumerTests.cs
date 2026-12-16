using System.Net;
using System.Text.Json;
using Amazon.SQS.Model;
using Defra.TradeImports.Messaging.Consuming;
using Defra.TradeImports.Messaging.Publishing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Refit;
using Trade.Gateway.Api.Client.Clients;
using Trade.Gateway.Api.Contract.Certificate;
using TradeGatewayPublisher.Config;
using TradeGatewayPublisher.Features.DocomChanges;

namespace TradeGatewayPublisher.Tests.Features.DocomChanges;

public class DocomUpdateConsumerTests
{
    private readonly ITracesGatewayDocomClient _gateway = Substitute.For<ITracesGatewayDocomClient>();
    private readonly ISnsPublisher _sns = Substitute.For<ISnsPublisher>();
    private readonly DocomUpdateConsumer _sut;
    private readonly IOptions<TracesUpdatePublisherOptions> _options = TestTracesOptions.TracesUpdatePublisherOptions;

    public DocomUpdateConsumerTests()
    {
        var response = new ApiResponse<DefraUNVTDDOCOMProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDDOCOMProfile()
            {
                SpecifiedConsignment = new Consignment(),
                ExchangedDocument = new ExchangedDocument() { Identifier = "DOCOM.GB.2026.1234567" },
            },
            new RefitSettings()
        );

        _gateway.GetDocomCertification("1", Arg.Any<CancellationToken>()).Returns(response);

        _sut = new DocomUpdateConsumer(_gateway, _sns, _options, NullLogger<DocomUpdateConsumer>.Instance);
    }

    [Fact]
    public async Task ConsumeAsync_should_publish_the_certificate_with_a_duplication_id()
    {
        await _sut.ConsumeAsync(CreateContext("1"), CancellationToken.None);

        await _sns.Received(1)
            .PublishAsync(
                _options.Value.DocomTopicArn,
                Arg.Any<string>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Is<string>(duplicationId => !string.IsNullOrWhiteSpace(duplicationId)),
                Arg.Any<string>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>()
            );
    }

    private static MessageContext CreateContext(string id)
    {
        var body = JsonSerializer.Serialize(
            new DefraUNVTDDOCOMSummaryProfileItem
            {
                Id = id,
                Origin = "Origin",
                Destination = "Destination",
                Created = DateTime.UtcNow,
                Updated = DateTime.UtcNow,
            }
        );

        return new MessageContext
        {
            Message = new Message { Body = body },
            QueueUrl = "queue-url",
            Body = body,
            ConsumerType = typeof(DocomUpdateConsumer),
        };
    }
}
