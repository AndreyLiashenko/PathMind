using PathMind.Core.Enums;
using PathMind.Core.Models;
using PathMind.FuzzyAdaptive;
using PathMind.Graph;
using PathMind.ML;
using PathMind.Routing;

namespace PathMind.ML.Tests;

public sealed class OnnxEdgeSpeedPredictionServiceTests
{
    [Fact]
    public void Predictor_ShouldLoadExportedModelAndEstimatePositiveSpeed()
    {
        var graph = LoadGraph();
        var adaptiveWeights = new AdaptiveEdgeWeightService(graph, new FuzzyInferenceEngine());
        var predictor = CreatePredictor(adaptiveWeights);

        var prediction = predictor.PredictForEdge(graph.Edges.Single(edge => edge.Id == 8));

        Assert.True(predictor.IsModelLoaded);
        Assert.True(prediction.PredictedSpeedKph > 0d);
        Assert.True(prediction.PredictedTravelTimeSeconds > 0d);
    }

    [Fact]
    public void AStarTgnn_ShouldUseAdaptiveWeightsAndChangeRoute()
    {
        var graph = LoadGraph();
        var adaptiveWeights = new AdaptiveEdgeWeightService(graph, new FuzzyInferenceEngine());
        adaptiveWeights.ReplaceRules(new FuzzyRuleSet(
            DateTimeOffset.UtcNow,
            [new FuzzyRule([0.2d, 0.9d, -0.5d], [0.1d, 0.1d, 0.1d], 0.9d)],
            [1d, 1d, 2.5d]));
        adaptiveWeights.ApplyObservation(new TrafficEdgeObservation(
            8,
            10d,
            new FuzzyFeatureVector(0.2d, 0.9d, -0.5d)));

        using var predictor = CreatePredictor(adaptiveWeights);
        var baseEngine = new RoutingEngine(graph);
        var tgnnEngine = new RoutingEngine(graph, adaptiveWeights, predictor);

        var baseRoute = baseEngine.FindRoute(1, 6, RoutingMethod.Dijkstra, HeuristicType.None, RouteCostMode.Base);
        var predictedRoute = tgnnEngine.FindRoute(1, 6, RoutingMethod.AStarTgnn);

        Assert.Equal(new[] { 1, 2, 4, 6 }, baseRoute.Route.NodePath);
        Assert.Equal(new[] { 1, 2, 5, 6 }, predictedRoute.Route.NodePath);
        Assert.Equal(RouteCostMode.Adaptive, predictedRoute.CostMode);
        Assert.Equal(HeuristicType.Tgnn, predictedRoute.Heuristic);
    }

    private static CsrGraph LoadGraph() =>
        new JsonRoadGraphLoader().Load(GetGraphPath("pathmind-demo.json")).Graph;

    private static OnnxEdgeSpeedPredictionService CreatePredictor(AdaptiveEdgeWeightService adaptiveWeights) =>
        new(
            adaptiveWeights,
            new MlModelOptions
            {
                ModelPath = GetRepoPath("models", "tgnn-edge-speed.onnx"),
                MetadataPath = GetRepoPath("models", "tgnn-edge-speed.metadata.json")
            });

    private static string GetGraphPath(string fileName) => GetRepoPath("data", "graphs", fileName);

    private static string GetRepoPath(params string[] segments) => Path.GetFullPath(
        Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }.Concat(segments).ToArray()));
}
