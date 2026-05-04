namespace PathMind.Simulation.Api.DTOs;

public sealed record SimulationVehicleDto(
    int VehicleId,
    int SourceId,
    int TargetId,
    int CurrentNodeId,
    int? CurrentEdgeId,
    double EdgeProgressPercent,
    double Latitude,
    double Longitude,
    bool IsCompleted);
