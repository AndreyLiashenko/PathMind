namespace PathMind.Core.Models;

public sealed record Edge(
    int Id,
    int SourceId,
    int TargetId,
    double LengthMeters,
    double SpeedKph,
    string RoadClass = "local")
{
    public double TravelTimeSeconds => LengthMeters / Math.Max(SpeedKph, 1d) * 3.6d;
}
