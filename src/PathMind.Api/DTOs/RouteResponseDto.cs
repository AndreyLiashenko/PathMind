using PathMind.Core.Enums;

namespace PathMind.Api.DTOs;

public sealed record RouteResponseDto(
    int Source,
    int Target,
    RoutingMethod Algorithm,
    HeuristicType Heuristic,
    RouteCostMode CostMode,
    IReadOnlyList<int> Path,
    double TotalDistanceMeters,
    double TotalEtaSeconds,
    int NodesExplored,
    IReadOnlyList<int> ExploredNodeIds,
    double SearchTimeMs);
