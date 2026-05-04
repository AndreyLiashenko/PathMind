using System.Diagnostics;
using PathMind.Core.Enums;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;
using PathMind.Routing.Heuristics;

namespace PathMind.Routing;

public sealed class RoutingEngine : IRoutingEngine
{
    private readonly IRoadGraph _graph;
    private readonly IAdaptiveEdgeWeightService? _adaptiveEdgeWeightService;
    private readonly IEdgeSpeedPredictionService? _edgeSpeedPredictionService;
    private readonly INodeTgnnPredictionService? _nodeTgnnPredictionService;

    public RoutingEngine(
        IRoadGraph graph,
        IAdaptiveEdgeWeightService? adaptiveEdgeWeightService = null,
        IEdgeSpeedPredictionService? edgeSpeedPredictionService = null,
        INodeTgnnPredictionService? nodeTgnnPredictionService = null)
    {
        _graph = graph;
        _adaptiveEdgeWeightService = adaptiveEdgeWeightService;
        _edgeSpeedPredictionService = edgeSpeedPredictionService;
        _nodeTgnnPredictionService = nodeTgnnPredictionService;
    }

    public RouteSearchResult FindRoute(
        int sourceId,
        int targetId,
        RoutingMethod method = RoutingMethod.Dijkstra,
        HeuristicType heuristic = HeuristicType.None,
        RouteCostMode costMode = RouteCostMode.Base)
    {
        if (!_graph.ContainsNode(sourceId) || !_graph.ContainsNode(targetId))
        {
            throw new KeyNotFoundException("Both source and target nodes must exist in the graph.");
        }

        if (sourceId == targetId)
        {
            return new RouteSearchResult(
                new Route(new[] { sourceId }, Array.Empty<int>(), 0d, 0d),
                1,
                new[] { sourceId },
                0d,
                method,
                method == RoutingMethod.Dijkstra ? HeuristicType.None : NormalizeHeuristic(method, heuristic),
                costMode);
        }

        var resolvedCostMode = ResolveCostMode(method, costMode);
        var resolvedHeuristicType = NormalizeHeuristic(method, heuristic);
        var resolvedHeuristic = CreateHeuristic(resolvedHeuristicType);
        var targetNode = _graph.GetNode(targetId);
        var stopwatch = Stopwatch.StartNew();
        var distances = _graph.Nodes.ToDictionary(node => node.Id, _ => double.PositiveInfinity);
        var previousNodeByNode = new Dictionary<int, int>();
        var previousEdgeByNode = new Dictionary<int, int>();
        var visited = new HashSet<int>();
        var frontier = new PriorityQueue<int, double>();
        var exploredNodes = 0;

        distances[sourceId] = 0d;
        frontier.Enqueue(sourceId, 0d);

        while (frontier.TryDequeue(out var currentNodeId, out _))
        {
            if (!visited.Add(currentNodeId))
            {
                continue;
            }

            exploredNodes++;

            if (currentNodeId == targetId)
            {
                break;
            }

            foreach (var edgeIndex in _graph.GetOutgoingEdgeIndices(currentNodeId))
            {
                var edge = _graph.GetEdgeByIndex(edgeIndex);
                var candidateDistance = distances[currentNodeId] + ResolveTravelTimeSeconds(edge, resolvedCostMode);
                if (candidateDistance >= distances[edge.TargetId])
                {
                    continue;
                }

                distances[edge.TargetId] = candidateDistance;
                previousNodeByNode[edge.TargetId] = currentNodeId;
                previousEdgeByNode[edge.TargetId] = edgeIndex;
                var priority = candidateDistance + resolvedHeuristic.Estimate(_graph.GetNode(edge.TargetId), targetNode, candidateDistance);
                frontier.Enqueue(edge.TargetId, priority);
            }
        }

        stopwatch.Stop();

        if (!previousEdgeByNode.ContainsKey(targetId))
        {
            throw new InvalidOperationException(
                $"A route between nodes '{sourceId}' and '{targetId}' could not be found.");
        }

        var nodePath = new List<int> { targetId };
        var edgePath = new List<int>();
        var cursor = targetId;

        while (cursor != sourceId)
        {
            var edgeIndex = previousEdgeByNode[cursor];
            edgePath.Add(edgeIndex);
            cursor = previousNodeByNode[cursor];
            nodePath.Add(cursor);
        }

        nodePath.Reverse();
        edgePath.Reverse();

        var totalDistance = edgePath.Sum(edgeIndex => _graph.GetEdgeByIndex(edgeIndex).LengthMeters);

        return new RouteSearchResult(
            new Route(nodePath, edgePath, totalDistance, distances[targetId]),
            exploredNodes,
            visited.OrderBy(nodeId => nodeId).ToArray(),
            stopwatch.Elapsed.TotalMilliseconds,
            method,
            resolvedHeuristicType,
            resolvedCostMode);
    }

    private RouteCostMode ResolveCostMode(RoutingMethod method, RouteCostMode requestedCostMode) =>
        method == RoutingMethod.AStarTgnn ? RouteCostMode.Adaptive : requestedCostMode;

    private double ResolveTravelTimeSeconds(Edge edge, RouteCostMode costMode) =>
        costMode switch
        {
            RouteCostMode.Base => edge.TravelTimeSeconds,
            RouteCostMode.Adaptive => _adaptiveEdgeWeightService?.ResolveTravelTimeSeconds(edge, RouteCostMode.Adaptive) ?? edge.TravelTimeSeconds,
            RouteCostMode.Predicted => _edgeSpeedPredictionService?.PredictForEdge(edge).PredictedTravelTimeSeconds
                ?? throw new InvalidOperationException("The ONNX edge-speed predictor is not loaded."),
            _ => edge.TravelTimeSeconds
        };

    private HeuristicType NormalizeHeuristic(RoutingMethod method, HeuristicType heuristic) =>
        method switch
        {
            RoutingMethod.Dijkstra => HeuristicType.None,
            RoutingMethod.AStar when heuristic is HeuristicType.None => HeuristicType.Euclidean,
            RoutingMethod.AStar when heuristic is HeuristicType.Euclidean or HeuristicType.Haversine => heuristic,
            RoutingMethod.AStarTgnn => HeuristicType.Tgnn,
            RoutingMethod.AStar => throw new NotSupportedException($"Heuristic '{heuristic}' is not available yet."),
            _ => throw new NotSupportedException($"Routing method '{method}' is not available yet.")
        };

    private IHeuristic CreateHeuristic(HeuristicType heuristicType)
    {
        var maxSpeedKph = _graph.GetStats().MaxSpeedKph;

        return heuristicType switch
        {
            HeuristicType.None => new NullHeuristic(),
            HeuristicType.Euclidean => new EuclideanHeuristic(maxSpeedKph),
            HeuristicType.Haversine => new HaversineHeuristic(maxSpeedKph),
            HeuristicType.Tgnn => new TgnnHeuristic(maxSpeedKph, _nodeTgnnPredictionService),
            _ => throw new NotSupportedException($"Heuristic '{heuristicType}' is not available yet.")
        };
    }
}
