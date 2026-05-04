using PathMind.Core.Enums;

namespace PathMind.Core.Models.Messaging;

public sealed record RouteComparisonCompletedMessage(
    int SourceId,
    int TargetId,
    HeuristicType Heuristic,
    RouteCostMode CostMode,
    string GraphName,
    IReadOnlyList<int> DijkstraPath,
    IReadOnlyList<int> AStarPath,
    IReadOnlyList<int> AStarTgnnPath,
    int DijkstraNodesExplored,
    int AStarNodesExplored,
    int AStarTgnnNodesExplored,
    double AStarNodeReductionPercent,
    double AStarSearchTimeReductionPercent,
    double AStarTgnnNodeReductionPercent,
    double AStarTgnnSearchTimeReductionPercent,
    DateTimeOffset CompletedAtUtc);
