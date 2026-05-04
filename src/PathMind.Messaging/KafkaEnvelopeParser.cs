using System.Text.Json;

namespace PathMind.Messaging;

public static class KafkaEnvelopeParser
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public static bool TryDeserialize<TPayload>(string payload, out KafkaEnvelope<TPayload>? envelope)
    {
        envelope = null;

        try
        {
            envelope = JsonSerializer.Deserialize<KafkaEnvelope<TPayload>>(payload, SerializerOptions);
            return envelope is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
