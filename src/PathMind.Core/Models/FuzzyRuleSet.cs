namespace PathMind.Core.Models;

public sealed record FuzzyRuleSet(
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<FuzzyRule> Rules,
    IReadOnlyList<double> FeatureWeights);
