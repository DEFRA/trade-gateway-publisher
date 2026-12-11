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

    public IEnumerable<PublishTopic> Topics()
    {
        return [.. ChedTopics, .. IntraTopics, .. ClassificationTreeNodeTopics];
    }
}

public static class TracesServiceBusOptionsExtensions
{
    public static string ConnectionName(this TracesServiceBusOptions options, string publishKey) =>
        options
            .AsbConnections.Single(connection =>
                connection.ConnectionKey
                == options.Topics().First(topic => topic.PublishKey == publishKey).ConnectionKey
            )
            .Name
        ?? publishKey;
}

[ExcludeFromCodeCoverage]
public class PublishTopic
{
    public required string PublishKey { get; init; }

    public required string ConnectionKey { get; init; }

    public required string TopicName { get; init; }

    public string? Name { get; init; }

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

    public string? Name { get; init; }

    // Optional connection string used for development/emulator scenarios (Shared Access Key)
    public string? ConnectionString { get; init; }

    public EntraOptions? EntraOptions { get; set; }
}
