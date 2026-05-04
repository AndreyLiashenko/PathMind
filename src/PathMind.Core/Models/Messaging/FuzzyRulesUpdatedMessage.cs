namespace PathMind.Core.Models.Messaging;

public sealed record FuzzyRulesUpdatedMessage(
    string GraphName,
    long TickCount,
    double ElapsedSimulationSeconds,
    IReadOnlyList<double> FeatureWeights,
    IReadOnlyList<AdaptiveFuzzyRule> Rules,
    DateTimeOffset GeneratedAtUtc);
