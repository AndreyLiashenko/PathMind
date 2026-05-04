namespace PathMind.Core.Models.Messaging;

public sealed record SimulationStartedMessage(
    string GraphName,
    int VehicleCount,
    int TickIntervalMs,
    double SpeedMultiplier,
    long TickCount,
    double ElapsedSimulationSeconds,
    DateTimeOffset StartedAtUtc);
