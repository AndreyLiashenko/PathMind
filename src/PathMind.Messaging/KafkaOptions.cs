namespace PathMind.Messaging;

public sealed class KafkaOptions
{
    public const string SectionName = "Kafka";

    public bool Enabled { get; init; }

    public string BootstrapServers { get; init; } = "localhost:9092";

    public string ClientId { get; init; } = "pathmind-api";
}
