using PathMind.Core.Enums;

namespace PathMind.Core.Models.Messaging;

public sealed record RoutingRequestedMessage(
    int SourceId,
    int TargetId,
    RoutingMethod Algorithm,
    HeuristicType Heuristic,
    RouteCostMode CostMode,
    string GraphName,
    DateTimeOffset RequestedAtUtc);
