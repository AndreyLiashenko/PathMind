namespace PathMind.Core.Models;

public sealed record SimulatedVehicleStatus(
    int VehicleId,
    int SourceId,
    int TargetId,
    int CurrentNodeId,
    int? CurrentEdgeId,
    double EdgeProgressPercent,
    double Latitude,
    double Longitude,
    bool IsCompleted);
