using System.Text.Json;
using PathMind.Core.Models;

namespace PathMind.Graph;

public sealed class JsonRoadGraphLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public LoadedGraphAsset Load(string filePath, string? activeGraphName = null)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Graph file '{filePath}' was not found.");
        }

        using var stream = File.OpenRead(filePath);
        var document = JsonSerializer.Deserialize<GraphFileDocument>(stream, SerializerOptions)
            ?? throw new InvalidOperationException($"Graph file '{filePath}' is empty or invalid.");

        if (string.IsNullOrWhiteSpace(document.Name))
        {
            throw new InvalidOperationException($"Graph file '{filePath}' does not define a graph name.");
        }

        if (document.Nodes.Count == 0)
        {
            throw new InvalidOperationException($"Graph file '{filePath}' does not define any nodes.");
        }

        var nodes = document.Nodes
            .Select(node => new Node(
                node.Id,
                new Coordinate(node.Latitude, node.Longitude),
                node.Name))
            .ToArray();

        var edges = document.Edges
            .Select(edge => new Edge(
                edge.Id,
                edge.SourceId,
                edge.TargetId,
                edge.LengthMeters,
                edge.SpeedKph,
                edge.RoadClass))
            .ToArray();

        var graph = CsrGraphBuilder.Build(nodes, edges);
        var metadata = new AvailableGraph(
            document.Name,
            document.DisplayName ?? document.Name,
            document.Description ?? string.Empty,
            graph.Nodes.Count,
            graph.Edges.Count,
            string.Equals(document.Name, activeGraphName, StringComparison.OrdinalIgnoreCase));

        return new LoadedGraphAsset(metadata, graph);
    }

    public sealed record LoadedGraphAsset(AvailableGraph Metadata, CsrGraph Graph);

    private sealed class GraphFileDocument
    {
        public string Name { get; init; } = string.Empty;

        public string? DisplayName { get; init; }

        public string? Description { get; init; }

        public List<GraphNodeDocument> Nodes { get; init; } = [];

        public List<GraphEdgeDocument> Edges { get; init; } = [];
    }

    private sealed class GraphNodeDocument
    {
        public int Id { get; init; }

        public string Name { get; init; } = string.Empty;

        public double Latitude { get; init; }

        public double Longitude { get; init; }
    }

    private sealed class GraphEdgeDocument
    {
        public int Id { get; init; }

        public int SourceId { get; init; }

        public int TargetId { get; init; }

        public double LengthMeters { get; init; }

        public double SpeedKph { get; init; }

        public string RoadClass { get; init; } = "local";
    }
}
