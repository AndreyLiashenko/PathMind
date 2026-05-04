using PathMind.Core.Interfaces;
using PathMind.Core.Models;
using PathMind.Core.Models.Messaging;
using PathMind.Routing.Heuristics;

namespace PathMind.Routing.Tests;

public sealed class TgnnHeuristicTests
{
    [Fact]
    public void Estimate_ShouldUsePredictedNodeSpeedWhenAvailable()
    {
        var current = new Node(1, new Coordinate(50.4501d, 30.5234d), "A");
        var target = new Node(2, new Coordinate(50.4541d, 30.5334d), "B");
        var heuristic = new TgnnHeuristic(100d, new StubNodeTgnnPredictionService(25d));
        var fallback = new EuclideanHeuristic(100d);

        var estimate = heuristic.Estimate(current, target, 12d);
        var fallbackEstimate = fallback.Estimate(current, target, 12d);

        Assert.True(estimate > fallbackEstimate);
    }

    [Fact]
    public void Estimate_ShouldPassArrivalTimeToPredictionCache()
    {
        var current = new Node(1, new Coordinate(50.4501d, 30.5234d), "A");
        var target = new Node(2, new Coordinate(50.4541d, 30.5334d), "B");
        var heuristic = new TgnnHeuristic(100d, new StepAwareNodeTgnnPredictionService());

        var earlyEstimate = heuristic.Estimate(current, target, 60d);
        var lateEstimate = heuristic.Estimate(current, target, 420d);

        Assert.NotEqual(earlyEstimate, lateEstimate);
        Assert.True(lateEstimate > earlyEstimate);
    }

    private sealed class StubNodeTgnnPredictionService(double speedKph) : INodeTgnnPredictionService
    {
        public bool IsModelLoaded => true;

        public bool IsReady => true;

        public void Reset()
        {
        }

        public void ApplyTrafficBatch(TrafficObservationBatchMessage batch)
        {
        }

        public bool TryGetPredictedSpeedKph(int nodeId, double arrivalTimeSeconds, out double predictedSpeedKph)
        {
            predictedSpeedKph = speedKph;
            return true;
        }

        public NodeTgnnModelStatus GetStatus() =>
            new(true, true, true, "model.onnx", "metadata.json", "irpin", 12, 12, 1, 0, null, 300d, 1, 0, [], 1);
    }

    private sealed class StepAwareNodeTgnnPredictionService : INodeTgnnPredictionService
    {
        public bool IsModelLoaded => true;

        public bool IsReady => true;

        public void Reset()
        {
        }

        public void ApplyTrafficBatch(TrafficObservationBatchMessage batch)
        {
        }

        public bool TryGetPredictedSpeedKph(int nodeId, double arrivalTimeSeconds, out double predictedSpeedKph)
        {
            predictedSpeedKph = arrivalTimeSeconds < 300d ? 35d : 12d;
            return true;
        }

        public NodeTgnnModelStatus GetStatus() =>
            new(true, true, true, "model.onnx", "metadata.json", "irpin", 12, 12, 1, 0, null, 300d, 1, 0, [], 1);
    }
}
