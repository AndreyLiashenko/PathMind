using PathMind.Core.Models;

namespace PathMind.Core.Interfaces;

public interface IRoadGraph
{
    IReadOnlyList<Node> Nodes { get; }

    IReadOnlyList<Edge> Edges { get; }

    bool ContainsNode(int nodeId);

    Node GetNode(int nodeId);

    Edge GetEdgeByIndex(int edgeIndex);

    IReadOnlyList<int> GetOutgoingEdgeIndices(int nodeId);

    GraphStats GetStats();
}
