using AwesomeAssertions;
using Trade.Gateway.Api.Contract.Certificate;
using Trade.Gateway.Api.Contract.Events;

namespace Infrastructure.Tests;

public class DocomEventEnvelopeExtensionsTests
{
    private const string SchemaUri =
        "https://github.com/DEFRA/trade-imports-schemas/blob/main/schemas/profiles/imports/eu/defra-unvtd-profile-docom-v1.schema.json";

    [Fact]
    public void ToEventEnvelope_WithDocomProfile_BuildsTheEnvelope()
    {
        var docom = new DefraUNVTDDOCOMProfile
        {
            SpecifiedConsignment = new Consignment(),
            ExchangedDocument = new ExchangedDocument { Identifier = "DOCOM.ES.2026.0000001" },
        };

        var result = docom.ToEventEnvelope("correlation-id");

        result.EventId.Should().NotBeEmpty();
        result.AggregateType.Should().Be("TracesDocom");
        result.SubType.Should().Be("DOCOM");
        result.AggregateId.Should().Be("Imports.TracesDocom.DOCOM.DOCOM.ES.2026.0000001");
        result.EventType.Should().Be("Trade.Gateway.Api.Contract.Certificate.DefraUNVTDDOCOMProfile");
        result.Timestamp.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        result.Data.Should().BeSameAs(docom);
        result.Metadata.CorrelationId.Should().Be("correlation-id");
        result.Metadata.SchemaVersion.Should().Be("1.0.0");
        result.Metadata.SchemaUri.Should().Be(new Uri(SchemaUri));
    }

    [Fact]
    public void ToEventEnvelope_WithDocomProfile_MatchesTheShapeOfTheContractIntraEnvelope()
    {
        var document = new ExchangedDocument { Identifier = "X.ES.2026.0000001" };

        var docom = new DefraUNVTDDOCOMProfile
        {
            SpecifiedConsignment = new Consignment(),
            ExchangedDocument = document,
        }.ToEventEnvelope("correlation-id");
        var intra = new DefraUNVTDINTRAProfile
        {
            SpecifiedConsignment = new Consignment(),
            ExchangedDocument = document,
        }.ToEventEnvelope("correlation-id");

        docom.SubType.Should().Be(intra.SubType);
        docom.AggregateId.Should().Be(intra.AggregateId.Replace("TracesIntra", "TracesDocom"));
        docom.EventType.Should().Be(intra.EventType.Replace("INTRA", "DOCOM"));
        docom.AggregateVersion.Should().Be(intra.AggregateVersion);
        docom.Metadata.SchemaVersion.Should().Be(intra.Metadata.SchemaVersion);
    }
}
