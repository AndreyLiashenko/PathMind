namespace PathMind.Core.Models;

public sealed record SimulationStartOptions(
    int VehicleCount,
    int TickIntervalMs,
    double SpeedMultiplier,
    int RandomSeed);
