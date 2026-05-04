using System.ComponentModel.DataAnnotations;
using PathMind.Core.Enums;

namespace PathMind.Api.DTOs;

public sealed class FindRouteRequestDto
{
    [Range(1, int.MaxValue)]
    public int Source { get; init; }

    [Range(1, int.MaxValue)]
    public int Target { get; init; }

    public RoutingMethod Algorithm { get; init; } = RoutingMethod.Dijkstra;

    public HeuristicType Heuristic { get; init; } = HeuristicType.None;

    public RouteCostMode CostMode { get; init; } = RouteCostMode.Base;
}
