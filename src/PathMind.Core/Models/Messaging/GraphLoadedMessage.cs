namespace PathMind.Core.Models.Messaging;

public sealed record GraphLoadedMessage(
    string GraphName,
    int NodeCount,
    int EdgeCount,
    DateTimeOffset LoadedAtUtc);
