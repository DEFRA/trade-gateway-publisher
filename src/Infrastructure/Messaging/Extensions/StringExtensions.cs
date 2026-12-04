namespace Infrastructure.Messaging.Extensions
{
    public static class StringExtensions
    {
        public static string ToTopicNameFromTopicArn(this string topicArn)
        {
            var parts = topicArn.Split(':');
            return parts.Length < 6 ? throw new FormatException("Invalid SNS Topic ARN format.") : parts[^1];
        }

        public static string ToTopicKey(this string topicName)
        {
            var name = topicName[(topicName.LastIndexOf(':') + 1)..];

            return name.EndsWith(".fifo") ? name[..^5] : name;
        }
    }
}
