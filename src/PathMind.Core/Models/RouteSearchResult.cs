using PathMind.Core.Enums;

namespace PathMind.Core.Models;

public sealed record RouteSearchResult(
    Route Route,
    int NodesExplored,
    IReadOnlyList<int> ExploredNodeIds,
    double SearchTimeMs,
    RoutingMethod Algorithm,
    HeuristicType Heuristic,
    RouteCostMode CostMode);
