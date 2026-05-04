using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.Routing.Heuristics;

public sealed class TgnnHeuristic : IHeuristic
{
    private readonly EuclideanHeuristic _fallback;
    private readonly INodeTgnnPredictionService? _nodeTgnnPredictionService;

    public TgnnHeuristic(double maxSpeedKph, INodeTgnnPredictionService? nodeTgnnPredictionService = null)
    {
        _fallback = new EuclideanHeuristic(maxSpeedKph);
        _nodeTgnnPredictionService = nodeTgnnPredictionService;
    }

    public double Estimate(Node current, Node target, double arrivalTimeSeconds = 0d)
    {
        if (_nodeTgnnPredictionService?.TryGetPredictedSpeedKph(current.Id, arrivalTimeSeconds, out var predictedSpeedKph) == true &&
            predictedSpeedKph > 0d)
        {
            var averageLatitudeRadians = (current.Coordinate.Latitude + target.Coordinate.Latitude) * Math.PI / 360d;
            var latMeters = (target.Coordinate.Latitude - current.Coordinate.Latitude) * 111_320d;
            var lonMeters = (target.Coordinate.Longitude - current.Coordinate.Longitude) * 111_320d * Math.Cos(averageLatitudeRadians);
            var distanceMeters = Math.Sqrt((latMeters * latMeters) + (lonMeters * lonMeters));
            return distanceMeters / predictedSpeedKph * 3.6d;
        }

        return _fallback.Estimate(current, target, arrivalTimeSeconds);
    }
}
