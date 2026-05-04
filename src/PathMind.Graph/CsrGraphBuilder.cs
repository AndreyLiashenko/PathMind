using PathMind.Core.Models;

namespace PathMind.Graph;

public static class CsrGraphBuilder
{
    public static CsrGraph Build(IEnumerable<Node> nodes, IEnumerable<Edge> edges)
    {
        var nodeArray = nodes.ToArray();
        if (nodeArray.Length == 0)
        {
            throw new InvalidOperationException("At least one node is required to build a graph.");
        }

        var nodeIndexById = new Dictionary<int, int>(nodeArray.Length);
        for (var index = 0; index < nodeArray.Length; index++)
        {
            if (!nodeIndexById.TryAdd(nodeArray[index].Id, index))
            {
                throw new InvalidOperationException($"Duplicate node id '{nodeArray[index].Id}' was provided.");
            }
        }

        var edgeArray = edges.ToArray();
        var outgoingCounts = new int[nodeArray.Length];

        foreach (var edge in edgeArray)
        {
            if (!nodeIndexById.ContainsKey(edge.SourceId) || !nodeIndexById.ContainsKey(edge.TargetId))
            {
                throw new InvalidOperationException(
                    $"Edge '{edge.Id}' references a node that does not exist in the graph.");
            }

            outgoingCounts[nodeIndexById[edge.SourceId]]++;
        }

        var rowOffsets = new int[nodeArray.Length + 1];
        for (var index = 0; index < nodeArray.Length; index++)
        {
            rowOffsets[index + 1] = rowOffsets[index] + outgoingCounts[index];
        }

        var adjacencyEdgeIndices = new int[edgeArray.Length];
        var writePositions = new int[nodeArray.Length];
        Array.Copy(rowOffsets, writePositions, nodeArray.Length);

        for (var edgeIndex = 0; edgeIndex < edgeArray.Length; edgeIndex++)
        {
            var sourceNodeIndex = nodeIndexById[edgeArray[edgeIndex].SourceId];
            adjacencyEdgeIndices[writePositions[sourceNodeIndex]++] = edgeIndex;
        }

        return new CsrGraph(nodeArray, edgeArray, nodeIndexById, rowOffsets, adjacencyEdgeIndices);
    }
}
