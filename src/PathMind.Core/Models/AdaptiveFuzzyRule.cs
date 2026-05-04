namespace PathMind.Core.Models;

public sealed record AdaptiveFuzzyRule(
    int RuleId,
    IReadOnlyList<double> Center,
    IReadOnlyList<double> Sigma,
    double Alpha,
    double Weight);
