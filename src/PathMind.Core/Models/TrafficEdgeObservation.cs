namespace PathMind.Core.Models;

public sealed record TrafficEdgeObservation(
    int EdgeId,
    double ObservedSpeedKph,
    FuzzyFeatureVector Features);
