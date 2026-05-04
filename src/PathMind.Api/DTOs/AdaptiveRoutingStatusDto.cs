namespace PathMind.Api.DTOs;

public sealed record AdaptiveRoutingStatusDto(
    bool HasRules,
    int RuleCount,
    IReadOnlyList<double> FeatureWeights,
    int UpdatedEdgeCount,
    IReadOnlyList<AdaptiveEdgeStateDto> Edges,
    IReadOnlyList<AdaptiveFuzzyRuleDto> Rules);
