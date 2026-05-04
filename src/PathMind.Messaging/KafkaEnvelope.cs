using System.Text.Json.Serialization;

namespace PathMind.Messaging;

public sealed record KafkaEnvelope<TPayload>(
    [property: JsonPropertyName("topic")] string Topic,
    [property: JsonPropertyName("messageType")] string MessageType,
    [property: JsonPropertyName("publishedAtUtc")] DateTimeOffset PublishedAtUtc,
    [property: JsonPropertyName("payload")] TPayload Payload);
