namespace PathMind.Core.Models.Messaging;

public sealed record SimulationTickMessage(
    string GraphName,
    int VehicleCount,
    int CompletedVehicleCount,
    long TickCount,
    double ElapsedSimulationSeconds,
    DateTimeOffset OccurredAtUtc);
