namespace PathMind.Api.DTOs;

public sealed record AdaptiveFuzzyRuleDto(
    int RuleId,
    IReadOnlyList<double> Center,
    IReadOnlyList<double> Sigma,
    double Alpha,
    double Weight);
