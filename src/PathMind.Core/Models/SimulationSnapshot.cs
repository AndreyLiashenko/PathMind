namespace PathMind.Core.Models;

public sealed record SimulationSnapshot(
    bool IsRunning,
    string GraphName,
    int VehicleCount,
    int CompletedVehicleCount,
    long TickCount,
    double ElapsedSimulationSeconds,
    int TickIntervalMs,
    double SpeedMultiplier,
    IReadOnlyList<SimulatedVehicleStatus> Vehicles);
