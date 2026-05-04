namespace PathMind.Core.Models;

public sealed record FuzzyRule(
    IReadOnlyList<double> Center,
    IReadOnlyList<double> Sigma,
    double Alpha,
    double Weight = 0d);
