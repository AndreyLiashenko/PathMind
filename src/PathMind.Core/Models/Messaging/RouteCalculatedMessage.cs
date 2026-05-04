using PathMind.Core.Enums;

namespace PathMind.Core.Models.Messaging;

public sealed record RouteCalculatedMessage(
    int SourceId,
    int TargetId,
    RoutingMethod Algorithm,
    HeuristicType Heuristic,
    RouteCostMode CostMode,
    string GraphName,
    IReadOnlyList<int> Path,
    double TotalDistanceMeters,
    double TotalEtaSeconds,
    int NodesExplored,
    double SearchTimeMs,
    DateTimeOffset CompletedAtUtc);
