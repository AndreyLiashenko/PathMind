using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.FuzzyAdaptive;

public sealed class AdaptiveRuleTrainerService : IAdaptiveRuleTrainer
{
    private readonly AdaptivePhaseSpaceClusterer _clusterer;
    private readonly IAdaptiveEdgeWeightService _adaptiveEdgeWeightService;
    private readonly object _syncRoot = new();

    public AdaptiveRuleTrainerService(IAdaptiveEdgeWeightService adaptiveEdgeWeightService)
    {
        _adaptiveEdgeWeightService = adaptiveEdgeWeightService;
        _clusterer = new AdaptivePhaseSpaceClusterer();
    }

    public void IngestObservations(IReadOnlyList<TrafficEdgeObservation> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        if (observations.Count == 0)
        {
            return;
        }

        lock (_syncRoot)
        {
            _clusterer.UpdateBatch(observations.Select(observation => observation.Features).ToArray());

            var rules = _clusterer.ExportRules();
            if (rules.Count > 0)
            {
                _adaptiveEdgeWeightService.ReplaceRules(new FuzzyRuleSet(
                    DateTimeOffset.UtcNow,
                    rules
                        .Select(rule => new FuzzyRule(rule.Center, rule.Sigma, rule.Alpha, rule.Weight))
                        .ToArray(),
                    _clusterer.FeatureWeights.ToArray()));
            }

            _adaptiveEdgeWeightService.ApplyObservations(observations);
        }
    }

    public void Reset()
    {
        lock (_syncRoot)
        {
            _clusterer.Reset();
            _adaptiveEdgeWeightService.Reset();
        }
    }
}
