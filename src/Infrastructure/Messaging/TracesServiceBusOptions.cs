using System.Diagnostics.CodeAnalysis;

namespace Infrastructure.Messaging;

[ExcludeFromCodeCoverage]
public class TracesServiceBusOptions
{
    public const string SectionName = "TracesServiceBus";

    public required PublishTopic[] ChedTopics { get; init; }

    public required PublishTopic[] IntraTopics { get; init; }

    public required PublishTopic[] ClassificationTreeNodeTopics { get; init; }

    public required AsbConnection[] AsbConnections { get; init; }
}

[ExcludeFromCodeCoverage]
public class PublishTopic
{
    public required string PublishKey { get; init; }

    public required string ConnectionKey { get; init; }

    public required string TopicName { get; init; }

    public double? MessageTtl { get; init; }
}

[ExcludeFromCodeCoverage]
public class EntraOptions
{
    // Fully qualified namespace to use for TokenCredential-based clients (e.g. "my-namespace.servicebus.windows.net")
    public required string Namespace { get; init; }

    public required string TenantId { get; init; }

    public required string ClientId { get; init; }

    public required string Scope { get; init; }

    public required string Audience { get; init; }

    public required string SigningAlgorithm { get; init; }
}

[ExcludeFromCodeCoverage]
public class AsbConnection
{
    public required string ConnectionKey { get; init; }

    // Optional connection string used for development/emulator scenarios (Shared Access Key)
    public string? ConnectionString { get; init; }

    public EntraOptions? EntraOptions { get; set; }
}
