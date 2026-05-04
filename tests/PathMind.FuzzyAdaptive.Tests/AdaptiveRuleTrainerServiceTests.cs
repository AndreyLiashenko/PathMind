using PathMind.Core.Models;
using PathMind.FuzzyAdaptive;
using PathMind.Graph;

namespace PathMind.FuzzyAdaptive.Tests;

public sealed class AdaptiveRuleTrainerServiceTests
{
    [Fact]
    public void IngestObservations_ShouldPublishRulesAndAdaptiveEdgeState()
    {
        var graph = new JsonRoadGraphLoader().Load(GetGraphPath("pathmind-demo.json")).Graph;
        var adaptiveWeights = new AdaptiveEdgeWeightService(graph, new FuzzyInferenceEngine());
        var trainer = new AdaptiveRuleTrainerService(adaptiveWeights);

        trainer.IngestObservations([
            CreateObservation(8, 18d, 0.78d, 0.22d, -0.15d),
            CreateObservation(8, 17.5d, 0.74d, 0.28d, -0.10d),
            CreateObservation(8, 16.9d, 0.71d, 0.34d, -0.05d),
            CreateObservation(8, 16.1d, 0.68d, 0.39d, 0.02d),
            CreateObservation(8, 15.8d, 0.65d, 0.44d, 0.08d),
            CreateObservation(8, 15.2d, 0.61d, 0.51d, 0.14d)
        ]);

        var status = adaptiveWeights.GetStatus(limit: 10);

        Assert.True(status.HasRules);
        Assert.NotEmpty(status.Rules);
        Assert.Single(status.Edges);
        Assert.Equal(8, status.Edges[0].EdgeId);
        Assert.InRange(status.Edges[0].LastAlpha, 0.01d, 0.99d);
        Assert.All(status.Rules, rule => Assert.InRange(rule.Alpha, 0.01d, 0.99d));
    }

    [Fact]
    public void Reset_ShouldClearRulesAndAdaptiveEdgeState()
    {
        var graph = new JsonRoadGraphLoader().Load(GetGraphPath("pathmind-demo.json")).Graph;
        var adaptiveWeights = new AdaptiveEdgeWeightService(graph, new FuzzyInferenceEngine());
        var trainer = new AdaptiveRuleTrainerService(adaptiveWeights);

        trainer.IngestObservations([
            CreateObservation(8, 18d, 0.78d, 0.22d, -0.15d),
            CreateObservation(8, 17.5d, 0.74d, 0.28d, -0.10d),
            CreateObservation(8, 16.9d, 0.71d, 0.34d, -0.05d),
            CreateObservation(8, 16.1d, 0.68d, 0.39d, 0.02d),
            CreateObservation(8, 15.8d, 0.65d, 0.44d, 0.08d),
            CreateObservation(8, 15.2d, 0.61d, 0.51d, 0.14d)
        ]);

        trainer.Reset();

        var status = adaptiveWeights.GetStatus(limit: 10);

        Assert.False(status.HasRules);
        Assert.Empty(status.Rules);
        Assert.Empty(status.Edges);
    }

    private static TrafficEdgeObservation CreateObservation(
        int edgeId,
        double observedSpeedKph,
        double speedEfficiency,
        double loadFactor,
        double trafficTrend) =>
        new(
            edgeId,
            observedSpeedKph,
            new FuzzyFeatureVector(speedEfficiency, loadFactor, trafficTrend));

    private static string GetGraphPath(string fileName) => Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "graphs", fileName));
}
