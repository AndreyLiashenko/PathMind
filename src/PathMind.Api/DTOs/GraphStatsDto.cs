namespace PathMind.Api.DTOs;

public sealed record GraphStatsDto(
    string GraphName,
    int NodeCount,
    int EdgeCount,
    double MinSpeedKph,
    double MaxSpeedKph,
    double AverageSpeedKph);
