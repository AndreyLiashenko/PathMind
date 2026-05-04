namespace PathMind.Api.DTOs;

public sealed record PredictedEdgeStateDto(
    int EdgeId,
    double BaseSpeedKph,
    double SeedSpeedKph,
    double PredictedSpeedKph,
    double PredictedTravelTimeSeconds,
    DateTimeOffset PredictedAtUtc);
