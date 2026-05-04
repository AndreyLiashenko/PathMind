namespace PathMind.Core.Models;

public sealed record FuzzyFeatureVector(
    double SpeedEfficiency,
    double LoadFactor,
    double TrafficTrend)
{
    public IReadOnlyList<double> AsArray() => [SpeedEfficiency, LoadFactor, TrafficTrend];
}
