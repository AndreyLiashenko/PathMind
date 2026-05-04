using PathMind.Core.Enums;
using PathMind.Core.Models;
using PathMind.FuzzyAdaptive;
using PathMind.Graph;
using PathMind.Routing;

namespace PathMind.FuzzyAdaptive.Tests;

public sealed class AdaptiveEdgeWeightServiceTests
{
    [Fact]
    public void InferAlpha_ShouldFavorClosestRule()
    {
        var engine = new FuzzyInferenceEngine();
        var alpha = engine.InferAlpha(
            CreateRuleSet(
                new FuzzyRule([0.2d, 0.9d, -0.5d], [0.15d, 0.15d, 0.15d], 0.9d),
                new FuzzyRule([0.8d, 0.1d, 0.2d], [0.15d, 0.15d, 0.15d], 0.2d)),
            new FuzzyFeatureVector(0.18d, 0.92d, -0.45d));

        Assert.InRange(alpha, 0.82d, 0.95d);
    }

    [Fact]
    public void AdaptiveWeights_ShouldRedirectRouteOnDemoGraph()
    {
        var graph = new JsonRoadGraphLoader().Load(GetGraphPath("pathmind-demo.json")).Graph;
        var adaptiveWeights = new AdaptiveEdgeWeightService(graph, new FuzzyInferenceEngine());
        adaptiveWeights.ReplaceRules(CreateRuleSet(
            new FuzzyRule([0.2d, 0.9d, -0.5d], [0.1d, 0.1d, 0.1d], 0.9d)));

        var updatedState = adaptiveWeights.ApplyObservation(
            new TrafficEdgeObservation(
                8,
                10d,
                new FuzzyFeatureVector(0.2d, 0.9d, -0.5d)));

        var baseEngine = new RoutingEngine(graph);
        var adaptiveEngine = new RoutingEngine(graph, adaptiveWeights);

        var baseRoute = baseEngine.FindRoute(1, 6, RoutingMethod.Dijkstra, HeuristicType.None, RouteCostMode.Base);
        var adaptiveRoute = adaptiveEngine.FindRoute(1, 6, RoutingMethod.Dijkstra, HeuristicType.None, RouteCostMode.Adaptive);

        Assert.Equal(new[] { 1, 2, 4, 6 }, baseRoute.Route.NodePath);
        Assert.Equal(new[] { 1, 2, 5, 6 }, adaptiveRoute.Route.NodePath);
        Assert.Equal(RouteCostMode.Adaptive, adaptiveRoute.CostMode);
        Assert.InRange(updatedState.CurrentSpeedKph, 14.4d, 14.6d);
        Assert.True(adaptiveRoute.Route.TotalEtaSeconds > baseRoute.Route.TotalEtaSeconds);
    }

    private static FuzzyRuleSet CreateRuleSet(params FuzzyRule[] rules) =>
        new(
            DateTimeOffset.UtcNow,
            rules,
            [1d, 1d, 2.5d]);

    private static string GetGraphPath(string fileName) => Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "graphs", fileName));
}
