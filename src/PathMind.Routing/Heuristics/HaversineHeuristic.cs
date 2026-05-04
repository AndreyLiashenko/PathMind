using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.Routing.Heuristics;

public sealed class HaversineHeuristic : IHeuristic
{
    private readonly double _maxSpeedKph;

    public HaversineHeuristic(double maxSpeedKph)
    {
        _maxSpeedKph = Math.Max(maxSpeedKph, 1d);
    }

    public double Estimate(Node current, Node target, double arrivalTimeSeconds = 0d)
    {
        const double EarthRadiusMeters = 6_371_000d;
        var startLatitude = DegreesToRadians(current.Coordinate.Latitude);
        var endLatitude = DegreesToRadians(target.Coordinate.Latitude);
        var latitudeDelta = DegreesToRadians(target.Coordinate.Latitude - current.Coordinate.Latitude);
        var longitudeDelta = DegreesToRadians(target.Coordinate.Longitude - current.Coordinate.Longitude);

        var haversine =
            Math.Sin(latitudeDelta / 2d) * Math.Sin(latitudeDelta / 2d) +
            Math.Cos(startLatitude) * Math.Cos(endLatitude) *
            Math.Sin(longitudeDelta / 2d) * Math.Sin(longitudeDelta / 2d);

        var centralAngle = 2d * Math.Atan2(Math.Sqrt(haversine), Math.Sqrt(1d - haversine));
        var distanceMeters = EarthRadiusMeters * centralAngle;

        return distanceMeters / _maxSpeedKph * 3.6d;
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180d;
}
