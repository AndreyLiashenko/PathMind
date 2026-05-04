using System.Text.Json;

namespace PathMind.Api.DTOs;

public sealed record PublishedMessageDto(
    string Topic,
    string MessageType,
    DateTimeOffset PublishedAtUtc,
    JsonElement Payload);
