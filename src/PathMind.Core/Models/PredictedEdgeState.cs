namespace PathMind.Core.Models;

public sealed record PredictedEdgeState(
    int EdgeId,
    double BaseSpeedKph,
    double SeedSpeedKph,
    double PredictedSpeedKph,
    double PredictedTravelTimeSeconds,
    DateTimeOffset PredictedAtUtc);
