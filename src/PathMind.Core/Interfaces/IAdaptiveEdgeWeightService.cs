using PathMind.Core.Enums;
using PathMind.Core.Models;

namespace PathMind.Core.Interfaces;

public interface IAdaptiveEdgeWeightService
{
    bool HasRules { get; }

    void ReplaceRules(FuzzyRuleSet ruleSet);

    void Reset();

    AdaptiveEdgeState ApplyObservation(TrafficEdgeObservation observation);

    IReadOnlyList<AdaptiveEdgeState> ApplyObservations(IReadOnlyList<TrafficEdgeObservation> observations);

    AdaptiveEdgeState? GetEdgeState(int edgeId);

    double ResolveTravelTimeSeconds(Edge edge, RouteCostMode costMode);

    AdaptiveRoutingStatus GetStatus(int limit = 25);
}
