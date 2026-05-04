using PathMind.Core.Enums;
using PathMind.Graph;
using PathMind.Routing;

namespace PathMind.Routing.Tests;

public sealed class RoutingEngineTests
{
    [Fact]
    public void FindRoute_ShouldReturnFastestPathOnDemoGraph()
    {
        var graph = new JsonRoadGraphLoader().Load(GetGraphPath("pathmind-demo.json")).Graph;
        var engine = new RoutingEngine(graph);

        var result = engine.FindRoute(1, 6, RoutingMethod.Dijkstra);

        Assert.Equal(new[] { 1, 2, 4, 6 }, result.Route.NodePath);
        Assert.Equal(2900d, result.Route.TotalDistanceMeters);
        Assert.Equal(201.6d, result.Route.TotalEtaSeconds, 1);
        Assert.True(result.NodesExplored >= 3);
        Assert.Equal(HeuristicType.None, result.Heuristic);
        Assert.Equal(RouteCostMode.Base, result.CostMode);
    }

    [Fact]
    public void FindRoute_ShouldReturnZeroLengthRouteForSameNode()
    {
        var graph = new JsonRoadGraphLoader().Load(GetGraphPath("pathmind-demo.json")).Graph;
        var engine = new RoutingEngine(graph);

        var result = engine.FindRoute(3, 3, RoutingMethod.Dijkstra);

        Assert.Equal(new[] { 3 }, result.Route.NodePath);
        Assert.Empty(result.Route.EdgePath);
        Assert.Equal(0d, result.Route.TotalDistanceMeters);
        Assert.Equal(0d, result.Route.TotalEtaSeconds);
    }

    [Theory]
    [InlineData(HeuristicType.Euclidean)]
    [InlineData(HeuristicType.Haversine)]
    public void AStar_ShouldMatchDijkstraPathAndExploreNoMoreNodes(HeuristicType heuristic)
    {
        var graph = new JsonRoadGraphLoader().Load(GetGraphPath("pathmind-demo.json")).Graph;
        var engine = new RoutingEngine(graph);

        var dijkstra = engine.FindRoute(1, 6, RoutingMethod.Dijkstra);
        var aStar = engine.FindRoute(1, 6, RoutingMethod.AStar, heuristic);

        Assert.Equal(dijkstra.Route.NodePath, aStar.Route.NodePath);
        Assert.Equal(dijkstra.Route.TotalEtaSeconds, aStar.Route.TotalEtaSeconds, 3);
        Assert.True(aStar.NodesExplored <= dijkstra.NodesExplored);
        Assert.Equal(heuristic, aStar.Heuristic);
    }

    private static string GetGraphPath(string fileName) => Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "graphs", fileName));
}
