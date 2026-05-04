namespace PathMind.Core.Models.Messaging;

public sealed record SimulationStoppedMessage(
    string GraphName,
    int VehicleCount,
    int CompletedVehicleCount,
    long TickCount,
    double ElapsedSimulationSeconds,
    DateTimeOffset StoppedAtUtc);
