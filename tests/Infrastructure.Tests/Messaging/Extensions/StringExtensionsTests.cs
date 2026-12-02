using AwesomeAssertions;
using Infrastructure.Messaging.Extensions;

namespace Infrastructure.Tests.Messaging.Extensions;

public class StringExtensionsTests
{
    private const string TopicName = "trade_gateway_publisher_ched_updates";

    [Theory]
    [InlineData("arn:aws:sns:eu-west-2:000000000000:{0}.fifo")]
    [InlineData("{0}.fifo")]
    [InlineData("{0}")]
    [InlineData("arn:aws:sns:eu-west-2:000000000000:{0}")]
    public void ToTopicKey_StripsTheArnPrefixAndFifoSuffix(string template)
    {
        string.Format(template, TopicName).ToTopicKey().Should().Be(TopicName);
    }

    [Theory]
    [InlineData("trade-gateway-publisher-ched.fifo")]
    [InlineData("trade-gateway-publisher-ched")]
    public void ToTopicKey_AsbTopicKeepsTheNameWithoutTheFifoSuffix(string topicName)
    {
        topicName.ToTopicKey().Should().Be("trade-gateway-publisher-ched");
    }
}
