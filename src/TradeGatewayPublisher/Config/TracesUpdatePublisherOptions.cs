using System.ComponentModel.DataAnnotations;

namespace TradeGatewayPublisher.Config;

public class TracesUpdatePublisherOptions
{
    public const string SectionName = "TracesUpdatePublisher";

    [Required]
    public required string IntraInternalTopicArn { get; init; }

    [Required]
    public required string IntraTopicArn { get; init; }

    [Required]
    public required string ChedInternalTopicArn { get; init; }

    [Required]
    public required string ChedTopicArn { get; init; }

    [Required]
    public required string DocomInternalTopicArn { get; init; }

    [Required]
    public required string DocomTopicArn { get; init; }

    [Required]
    public required string ClassificationTreeNodeInternalTopicArn { get; init; }

    [Required]
    public required string ClassificationTreeNodeTopicArn { get; init; }

    [Required]
    public required string[] ClassificationTreeIds { get; init; }

    public required int ReferenceDataCompressionThresholdBytes { get; init; } = 1024 * 768;
}
