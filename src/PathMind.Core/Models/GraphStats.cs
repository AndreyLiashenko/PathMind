namespace PathMind.Core.Models;

public sealed record GraphStats(
    int NodeCount,
    int EdgeCount,
    double MinSpeedKph,
    double MaxSpeedKph,
    double AverageSpeedKph);
