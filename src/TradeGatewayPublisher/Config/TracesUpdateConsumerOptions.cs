namespace TradeGatewayPublisher.Config;

using System.ComponentModel.DataAnnotations;

public class TracesUpdateConsumerOptions
{
    public const string SectionName = "TracesUpdateConsumer";

    [Required]
    public required string IntraQueueUrl { get; init; }

    [Required]
    public required string ChedQueueUrl { get; init; }

    [Required]
    public required string DocomQueueUrl { get; init; }

    [Required]
    public required string ClassificationTreeNodeQueueUrl { get; init; }

    [Required]
    public required string IntraQueueUrlForAsb { get; init; }

    [Required]
    public required string ChedQueueUrlForAsb { get; init; }

    [Required]
    public required string ClassificationTreeNodeQueueUrlForAsb { get; init; }
}
