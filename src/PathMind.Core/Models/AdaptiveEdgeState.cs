namespace PathMind.Core.Models;

public sealed record AdaptiveEdgeState(
    int EdgeId,
    double BaseSpeedKph,
    double CurrentSpeedKph,
    double CurrentTravelTimeSeconds,
    double LastAlpha,
    DateTimeOffset UpdatedAtUtc,
    FuzzyFeatureVector Features);
