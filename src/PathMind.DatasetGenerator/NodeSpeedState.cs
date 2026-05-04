using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.DatasetGenerator;

internal sealed class NodeSpeedState
{
    private readonly IReadOnlyDictionary<int, Edge> _edgeById;
    private readonly Dictionary<int, double> _currentSpeedByNodeId;

    private NodeSpeedState(
        IReadOnlyDictionary<int, Edge> edgeById,
        IReadOnlyDictionary<int, double> baseSpeedByNodeId)
    {
        _edgeById = edgeById;
        BaseSpeedByNodeId = baseSpeedByNodeId;
        _currentSpeedByNodeId = baseSpeedByNodeId.ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    public IReadOnlyDictionary<int, double> BaseSpeedByNodeId { get; }

    public static NodeSpeedState Create(IRoadGraph graph)
    {
        var outgoingSpeedsByNode = graph.Edges
            .GroupBy(edge => edge.SourceId)
            .ToDictionary(group => group.Key, group => group.Select(edge => edge.SpeedKph).ToArray());
        var incomingSpeedsByNode = graph.Edges
            .GroupBy(edge => edge.TargetId)
            .ToDictionary(group => group.Key, group => group.Select(edge => edge.SpeedKph).ToArray());
        var networkAverageSpeed = graph.Edges.Count == 0
            ? 0d
            : graph.Edges.Average(edge => edge.SpeedKph);

        var baseSpeedByNodeId = graph.Nodes.ToDictionary(
            node => node.Id,
            node =>
            {
                if (outgoingSpeedsByNode.TryGetValue(node.Id, out var outgoingSpeeds) && outgoingSpeeds.Length > 0)
                {
                    return Math.Round(outgoingSpeeds.Average(), 3);
                }

                if (incomingSpeedsByNode.TryGetValue(node.Id, out var incomingSpeeds) && incomingSpeeds.Length > 0)
                {
                    return Math.Round(incomingSpeeds.Average(), 3);
                }

                return Math.Round(networkAverageSpeed, 3);
            });

        return new NodeSpeedState(
            graph.Edges.ToDictionary(edge => edge.Id),
            baseSpeedByNodeId);
    }

    public void Reset()
    {
        _currentSpeedByNodeId.Clear();
        foreach (var pair in BaseSpeedByNodeId)
        {
            _currentSpeedByNodeId[pair.Key] = pair.Value;
        }
    }

    public void Apply(IReadOnlyList<TrafficEdgeObservation> observations)
    {
        var aggregatedSpeeds = new Dictionary<int, (double Total, int Count)>();
        foreach (var observation in observations)
        {
            if (!_edgeById.TryGetValue(observation.EdgeId, out var edge))
            {
                continue;
            }

            if (aggregatedSpeeds.TryGetValue(edge.SourceId, out var existing))
            {
                aggregatedSpeeds[edge.SourceId] = (existing.Total + observation.ObservedSpeedKph, existing.Count + 1);
            }
            else
            {
                aggregatedSpeeds[edge.SourceId] = (observation.ObservedSpeedKph, 1);
            }
        }

        foreach (var pair in aggregatedSpeeds)
        {
            _currentSpeedByNodeId[pair.Key] = Math.Round(pair.Value.Total / pair.Value.Count, 3);
        }
    }

    public double GetCurrentSpeed(int nodeId) => _currentSpeedByNodeId[nodeId];
}
