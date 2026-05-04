using PathMind.Core.Enums;
using PathMind.Core.Models;

namespace PathMind.Core.Interfaces;

public interface IRoutingEngine
{
    RouteSearchResult FindRoute(
        int sourceId,
        int targetId,
        RoutingMethod method = RoutingMethod.Dijkstra,
        HeuristicType heuristic = HeuristicType.None,
        RouteCostMode costMode = RouteCostMode.Base);
}
