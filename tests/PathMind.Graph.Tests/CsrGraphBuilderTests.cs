using PathMind.Graph;

namespace PathMind.Graph.Tests;

public sealed class CsrGraphBuilderTests
{
    [Fact]
    public void JsonRoadGraphLoader_ShouldExposeStableGraphStats()
    {
        var graph = new JsonRoadGraphLoader().Load(GetGraphPath("pathmind-demo.json")).Graph;

        var stats = graph.GetStats();

        Assert.Equal(6, stats.NodeCount);
        Assert.Equal(9, stats.EdgeCount);
        Assert.Equal(25d, stats.MinSpeedKph);
        Assert.Equal(70d, stats.MaxSpeedKph);
        Assert.Equal(47.2d, stats.AverageSpeedKph, 1);
    }

    [Fact]
    public void JsonRoadGraphLoader_ShouldReturnOutgoingEdgesForNode()
    {
        var graph = new JsonRoadGraphLoader().Load(GetGraphPath("pathmind-demo.json")).Graph;

        var outgoingEdges = graph.GetOutgoingEdgeIndices(1)
            .Select(graph.GetEdgeByIndex)
            .Select(edge => edge.TargetId)
            .ToArray();

        Assert.Equal(new[] { 2, 3 }, outgoingEdges);
    }

    [Fact]
    public void JsonGraphCatalog_ShouldLoadAlternativeGraphAndMarkItActive()
    {
        var catalog = new JsonGraphCatalog(GetGraphsDirectory(), "pathmind-demo", new JsonRoadGraphLoader());

        var loadedGraph = catalog.LoadGraph("pathmind-grid");
        var availableGraphs = catalog.GetAvailableGraphs();

        Assert.Equal("pathmind-grid", catalog.ActiveGraphName);
        Assert.Equal("PathMind Grid Testbed", loadedGraph.DisplayName);
        Assert.Contains(availableGraphs, graph => graph.Name == "pathmind-grid" && graph.IsActive);
        Assert.Equal(6, catalog.Nodes.Count);
    }

    private static string GetGraphsDirectory() => Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "graphs"));

    private static string GetGraphPath(string fileName) => Path.Combine(GetGraphsDirectory(), fileName);
}
