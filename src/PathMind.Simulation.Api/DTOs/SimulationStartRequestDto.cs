namespace PathMind.Simulation.Api.DTOs;

public sealed class SimulationStartRequestDto
{
    public int VehicleCount { get; init; }

    public int TickIntervalMs { get; init; }

    public double SpeedMultiplier { get; init; }

    public int RandomSeed { get; init; }
}
