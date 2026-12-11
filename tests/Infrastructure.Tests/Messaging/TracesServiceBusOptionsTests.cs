using AwesomeAssertions;
using Infrastructure.Messaging;

namespace Infrastructure.Tests.Messaging;

public class TracesServiceBusOptionsTests
{
    [Fact]
    public void ConnectionName_WhenConnectionHasName_ReturnsName()
    {
        CreateOptions("CDP").ConnectionName("MDM").Should().Be("CDP");
    }

    [Fact]
    public void ConnectionName_WhenConnectionHasNoName_FallsBackToPublishKey()
    {
        CreateOptions(null).ConnectionName("MDM").Should().Be("MDM");
    }

    [Fact]
    public void ConnectionName_WhenPublishKeyIsOnAnotherTopicArray_ResolvesTheSameConnection()
    {
        CreateOptions("CDP").ConnectionName("INTRA").Should().Be("CDP");
    }

    [Fact]
    public void ConnectionName_WhenSeveralTopicsShareThePublishKey_ResolvesTheSameConnection()
    {
        CreateOptions("CDP").ConnectionName("REFDATA").Should().Be("CDP");
    }

    private static TracesServiceBusOptions CreateOptions(string? name) =>
        new()
        {
            ChedTopics =
            [
                new PublishTopic
                {
                    PublishKey = "MDM",
                    ConnectionKey = "conn",
                    TopicName = "ched",
                },
            ],
            IntraTopics =
            [
                new PublishTopic
                {
                    PublishKey = "INTRA",
                    ConnectionKey = "conn",
                    TopicName = "intra",
                },
            ],
            ClassificationTreeNodeTopics =
            [
                new PublishTopic
                {
                    PublishKey = "REFDATA",
                    ConnectionKey = "conn",
                    TopicName = "refdata",
                },
                new PublishTopic
                {
                    PublishKey = "REFDATA",
                    ConnectionKey = "conn",
                    TopicName = "refdata-internal",
                },
            ],
            AsbConnections = [new AsbConnection { ConnectionKey = "conn", Name = name }],
        };
}
