using System.ComponentModel.DataAnnotations;

namespace PathMind.Api.DTOs;

public sealed class SimulationStartRequestDto
{
    [Range(1, 5000)]
    public int VehicleCount { get; init; } = 20;

    [Range(20, 5000)]
    public int TickIntervalMs { get; init; } = 100;

    [Range(0.1, 100)]
    public double SpeedMultiplier { get; init; } = 5d;

    public int RandomSeed { get; init; } = 42;
}
