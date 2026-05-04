using System.Text.Json;

namespace PathMind.Core.Models.Messaging;

public sealed record PublishedMessage(
    string Topic,
    string MessageType,
    DateTimeOffset PublishedAtUtc,
    JsonElement Payload)
{
    public static PublishedMessage Create<TMessage>(string topic, TMessage message, DateTimeOffset? publishedAtUtc = null) =>
        new(
            topic,
            typeof(TMessage).Name,
            publishedAtUtc ?? DateTimeOffset.UtcNow,
            JsonSerializer.SerializeToElement(message));
}
