namespace PathMind.Api.DTOs;

public sealed record AdaptiveEdgeStateDto(
    int EdgeId,
    double BaseSpeedKph,
    double CurrentSpeedKph,
    double CurrentTravelTimeSeconds,
    double LastAlpha,
    DateTimeOffset UpdatedAtUtc,
    double SpeedEfficiency,
    double LoadFactor,
    double TrafficTrend);
