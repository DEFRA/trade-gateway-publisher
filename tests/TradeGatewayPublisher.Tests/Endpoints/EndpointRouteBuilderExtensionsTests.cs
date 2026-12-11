using System.Net;
using AwesomeAssertions;
using Defra.TradeImports.Messaging.Publishing;
using Infrastructure.Messaging.Publishing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using NSubstitute;
using Refit;
using Trade.Gateway.Api.Client.Clients;
using Trade.Gateway.Api.Contract.Certificate;
using TradeGatewayPublisher.Config;
using TradeGatewayPublisher.Endpoints;

namespace TradeGatewayPublisher.Tests.Endpoints;

public class EndpointRouteBuilderExtensionsTests
{
    private readonly ITracesGatewayChedClient _gateway = Substitute.For<ITracesGatewayChedClient>();
    private readonly ITracesGatewayIntraClient _intraGateway = Substitute.For<ITracesGatewayIntraClient>();
    private readonly ISnsPublisher _sns = Substitute.For<ISnsPublisher>();
    private readonly IOptions<TracesUpdatePublisherOptions> _options = TestTracesOptions.TracesUpdatePublisherOptions;

    [Fact]
    public async Task PublishChed_WhenCertificateExists_ReturnsOkAndPublishesToSns()
    {
        var response = new ApiResponse<DefraUNVTDCHEDProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDCHEDProfile
            {
                SpecifiedConsignment = new Consignment(),
                ExchangedDocument = new ExchangedDocument { Identifier = "CHEDA.GB.2026.1234567" },
            },
            new RefitSettings()
        );
        _gateway.GetChedCertification("1", Arg.Any<CancellationToken>()).Returns(response);

        var result = await EndpointRouteBuilderExtensions.PublishChed(
            "1",
            _gateway,
            _sns,
            _options,
            CancellationToken.None
        );

        result.Should().BeOfType<Ok>();
        await _sns.Received(1)
            .PublishAsync(
                "test-ched-internal-topic",
                Arg.Any<string>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Is<string>(duplicationId => !string.IsNullOrWhiteSpace(duplicationId)),
                Arg.Any<string>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PublishChed_WhenCertificateDoesNotExist_ReturnsNotFoundAndDoesNotPublish()
    {
        var response = new ApiResponse<DefraUNVTDCHEDProfile>(
            new HttpResponseMessage(HttpStatusCode.NotFound),
            null,
            new RefitSettings()
        );
        _gateway.GetChedCertification("missing", Arg.Any<CancellationToken>()).Returns(response);

        var result = await EndpointRouteBuilderExtensions.PublishChed(
            "missing",
            _gateway,
            _sns,
            _options,
            CancellationToken.None
        );

        result.Should().BeOfType<NotFound>();
        await _sns.DidNotReceive()
            .PublishAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PublishItahc_WhenCertificateExists_ReturnsOkAndPublishesToSns()
    {
        var response = new ApiResponse<DefraUNVTDINTRAProfile>(
            new HttpResponseMessage(HttpStatusCode.OK),
            new DefraUNVTDINTRAProfile
            {
                SpecifiedConsignment = new Consignment(),
                ExchangedDocument = new ExchangedDocument { Identifier = "INTRA.GB.2026.1234567" },
            },
            new RefitSettings()
        );
        _intraGateway.GetIntraCertification("1", Arg.Any<CancellationToken>()).Returns(response);

        var result = await EndpointRouteBuilderExtensions.PublishItahc(
            "1",
            _intraGateway,
            _sns,
            _options,
            CancellationToken.None
        );

        result.Should().BeOfType<Ok>();
        await _sns.Received(1)
            .PublishAsync(
                "test-intra-internal-topic",
                Arg.Is<string>(body => body.Contains("\"1\"")),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Is<string>(duplicationId => duplicationId.StartsWith("1_")),
                Arg.Any<string>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PublishItahc_WhenCertificateDoesNotExist_ReturnsNotFoundAndDoesNotPublish()
    {
        var response = new ApiResponse<DefraUNVTDINTRAProfile>(
            new HttpResponseMessage(HttpStatusCode.NotFound),
            null,
            new RefitSettings()
        );
        _intraGateway.GetIntraCertification("missing", Arg.Any<CancellationToken>()).Returns(response);

        var result = await EndpointRouteBuilderExtensions.PublishItahc(
            "missing",
            _intraGateway,
            _sns,
            _options,
            CancellationToken.None
        );

        result.Should().BeOfType<NotFound>();
        await _sns.DidNotReceive()
            .PublishAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PublishItahc_WhenGatewayFails_ReturnsProblemAndDoesNotPublish()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "https://localhost/certificates/intras/broken");
        var apiException = await ApiException.Create(
            request,
            HttpMethod.Get,
            new HttpResponseMessage(HttpStatusCode.BadGateway) { RequestMessage = request },
            new RefitSettings()
        );
        var response = new ApiResponse<DefraUNVTDINTRAProfile>(
            new HttpResponseMessage(HttpStatusCode.BadGateway),
            null,
            new RefitSettings(),
            apiException
        );
        _intraGateway.GetIntraCertification("broken", Arg.Any<CancellationToken>()).Returns(response);

        var result = await EndpointRouteBuilderExtensions.PublishItahc(
            "broken",
            _intraGateway,
            _sns,
            _options,
            CancellationToken.None
        );

        var problem = result.Should().BeOfType<ProblemHttpResult>().Subject;
        problem.StatusCode.Should().Be(StatusCodes.Status502BadGateway);
        problem.ProblemDetails.Title.Should().Be("Error retrieving itahc");
        await _sns.DidNotReceive()
            .PublishAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Dictionary<string, string>>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
