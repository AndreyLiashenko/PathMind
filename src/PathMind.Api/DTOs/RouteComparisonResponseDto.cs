using PathMind.Core.Enums;

namespace PathMind.Api.DTOs;

public sealed record RouteComparisonResponseDto(
    RouteResponseDto Dijkstra,
    RouteResponseDto AStar,
    RouteResponseDto AStarTgnn,
    RouteCostMode CostMode,
    double AStarNodeReductionPercent,
    double AStarSearchTimeReductionPercent,
    double AStarTgnnNodeReductionPercent,
    double AStarTgnnSearchTimeReductionPercent);
