namespace PathMind.Api.DTOs;

public sealed record GraphEdgeDto(
    int Id,
    int SourceId,
    int TargetId,
    double LengthMeters,
    double SpeedKph,
    double TravelTimeSeconds,
    string RoadClass);
