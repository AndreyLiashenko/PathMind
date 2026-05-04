using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.Routing.Heuristics;

public sealed class EuclideanHeuristic : IHeuristic
{
    private readonly double _maxSpeedKph;

    public EuclideanHeuristic(double maxSpeedKph)
    {
        _maxSpeedKph = Math.Max(maxSpeedKph, 1d);
    }

    public double Estimate(Node current, Node target, double arrivalTimeSeconds = 0d)
    {
        var averageLatitudeRadians = (current.Coordinate.Latitude + target.Coordinate.Latitude) * Math.PI / 360d;
        var latMeters = (target.Coordinate.Latitude - current.Coordinate.Latitude) * 111_320d;
        var lonMeters = (target.Coordinate.Longitude - current.Coordinate.Longitude) * 111_320d * Math.Cos(averageLatitudeRadians);
        var distanceMeters = Math.Sqrt((latMeters * latMeters) + (lonMeters * lonMeters));

        return distanceMeters / _maxSpeedKph * 3.6d;
    }
}
