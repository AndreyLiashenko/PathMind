namespace PathMind.Simulation.Api.DTOs;

public sealed record SimulationStatusDto(
    bool IsRunning,
    string GraphName,
    int VehicleCount,
    int CompletedVehicleCount,
    long TickCount,
    double ElapsedSimulationSeconds,
    int TickIntervalMs,
    double SpeedMultiplier,
    IReadOnlyList<SimulationVehicleDto> Vehicles);
