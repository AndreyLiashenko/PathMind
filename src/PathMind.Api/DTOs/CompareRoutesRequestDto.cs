using System.ComponentModel.DataAnnotations;
using PathMind.Core.Enums;

namespace PathMind.Api.DTOs;

public sealed class CompareRoutesRequestDto
{
    [Range(1, int.MaxValue)]
    public int Source { get; init; }

    [Range(1, int.MaxValue)]
    public int Target { get; init; }

    public RoutingMethod Algorithm { get; init; } = RoutingMethod.AStar;

    public HeuristicType Heuristic { get; init; } = HeuristicType.Euclidean;

    public RouteCostMode CostMode { get; init; } = RouteCostMode.Base;
}
