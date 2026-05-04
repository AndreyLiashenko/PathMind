namespace PathMind.Core.Models;

public sealed record AdaptiveRoutingStatus(
    bool HasRules,
    int RuleCount,
    IReadOnlyList<double> FeatureWeights,
    int UpdatedEdgeCount,
    IReadOnlyList<AdaptiveEdgeState> Edges,
    IReadOnlyList<AdaptiveFuzzyRule> Rules);
