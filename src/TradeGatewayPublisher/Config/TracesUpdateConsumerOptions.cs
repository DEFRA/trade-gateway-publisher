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
    public required string ClassificationTreeNodeQueueUrl { get; init; }

    [Required]
    public required AsbPublishOption[] IntraAsbPublishOptions { get; init; }

    [Required]
    public required AsbPublishOption[] ChedAsbPublishOptions { get; init; }

    [Required]
    public required AsbPublishOption[] ClassificationTreeNodeAsbPublishOptions { get; init; }
}

public class AsbPublishOption
{
    public required string PublishKey { get; init; }
    public required string QueueUrlForAsb { get; init; }
}
