using Trade.Gateway.Api.Contract.Certificate;
using Trade.Gateway.Api.Contract.Events;

namespace Infrastructure;

/// <summary>
/// Trade.Gateway.Api.Contract does not provide a ToEventEnvelope overload for DOCOM yet. This mirrors the
/// envelope it builds for INTRA, and should be removed once the contract package supports DOCOM.
/// </summary>
public static class DocomEventEnvelopeExtensions
{
    private const string AggregateType = "TracesDocom";
    private const string SchemaVersion = "1.0.0";

    private static readonly Uri s_schemaUri = new(
        "https://github.com/DEFRA/trade-imports-schemas/blob/main/schemas/profiles/imports/eu/defra-unvtd-profile-docom-v1.schema.json"
    );

    public static EventEnvelope<DefraUNVTDDOCOMProfile> ToEventEnvelope(
        this DefraUNVTDDOCOMProfile data,
        string correlationId
    )
    {
        var subType = EventEnvelopeExtensions.GetSubType(data.ExchangedDocument)!;

        return new EventEnvelope<DefraUNVTDDOCOMProfile>
        {
            EventId = Guid.CreateVersion7(),
            AggregateType = AggregateType,
            SubType = subType,
            AggregateId = $"Imports.{AggregateType}.{subType}.{data.ExchangedDocument.Identifier}",
            EventType = typeof(DefraUNVTDDOCOMProfile).FullName!,
            Timestamp = DateTime.UtcNow,
            Data = data,
            Metadata = new EventEnvelopeMetadata
            {
                CorrelationId = correlationId,
                SchemaVersion = SchemaVersion,
                SchemaUri = s_schemaUri,
            },
        };
    }
}
