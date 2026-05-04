namespace PathMind.Core.Models.Messaging;

public sealed record TrafficObservationBatchMessage(
    string GraphName,
    long TickCount,
    double ElapsedSimulationSeconds,
    IReadOnlyList<TrafficEdgeObservation> Observations,
    DateTimeOffset OccurredAtUtc);
