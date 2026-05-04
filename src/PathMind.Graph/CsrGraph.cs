using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.Graph;

public sealed class CsrGraph : IRoadGraph
{
    private readonly Dictionary<int, int> _nodeIndexById;
    private readonly int[] _rowOffsets;
    private readonly int[] _adjacencyEdgeIndices;

    public CsrGraph(
        IReadOnlyList<Node> nodes,
        IReadOnlyList<Edge> edges,
        Dictionary<int, int> nodeIndexById,
        int[] rowOffsets,
        int[] adjacencyEdgeIndices)
    {
        Nodes = nodes;
        Edges = edges;
        _nodeIndexById = nodeIndexById;
        _rowOffsets = rowOffsets;
        _adjacencyEdgeIndices = adjacencyEdgeIndices;
    }

    public IReadOnlyList<Node> Nodes { get; }

    public IReadOnlyList<Edge> Edges { get; }

    public bool ContainsNode(int nodeId) => _nodeIndexById.ContainsKey(nodeId);

    public Node GetNode(int nodeId)
    {
        if (!_nodeIndexById.TryGetValue(nodeId, out var nodeIndex))
        {
            throw new KeyNotFoundException($"Node '{nodeId}' was not found in the graph.");
        }

        return Nodes[nodeIndex];
    }

    public Edge GetEdgeByIndex(int edgeIndex) => Edges[edgeIndex];

    public IReadOnlyList<int> GetOutgoingEdgeIndices(int nodeId)
    {
        if (!_nodeIndexById.TryGetValue(nodeId, out var nodeIndex))
        {
            throw new KeyNotFoundException($"Node '{nodeId}' was not found in the graph.");
        }

        var start = _rowOffsets[nodeIndex];
        var end = _rowOffsets[nodeIndex + 1];
        var count = end - start;
        if (count == 0)
        {
            return Array.Empty<int>();
        }

        var edgeIndices = new int[count];
        Array.Copy(_adjacencyEdgeIndices, start, edgeIndices, 0, count);
        return edgeIndices;
    }

    public GraphStats GetStats()
    {
        if (Edges.Count == 0)
        {
            return new GraphStats(Nodes.Count, 0, 0d, 0d, 0d);
        }

        var minSpeed = Edges.Min(edge => edge.SpeedKph);
        var maxSpeed = Edges.Max(edge => edge.SpeedKph);
        var averageSpeed = Edges.Average(edge => edge.SpeedKph);

        return new GraphStats(Nodes.Count, Edges.Count, minSpeed, maxSpeed, averageSpeed);
    }
}
