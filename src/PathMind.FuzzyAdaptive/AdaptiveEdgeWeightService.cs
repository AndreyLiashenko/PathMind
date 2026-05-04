using PathMind.Core.Enums;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.FuzzyAdaptive;

public sealed class AdaptiveEdgeWeightService : IAdaptiveEdgeWeightService
{
    private readonly IRoadGraph _graph;
    private readonly FuzzyInferenceEngine _fuzzyInferenceEngine;
    private readonly object _syncRoot = new();
    private readonly Dictionary<int, Edge> _edgeById;
    private readonly Dictionary<int, AdaptiveEdgeState> _adaptiveEdges = [];
    private FuzzyRuleSet? _ruleSet;

    public AdaptiveEdgeWeightService(IRoadGraph graph, FuzzyInferenceEngine fuzzyInferenceEngine)
    {
        _graph = graph;
        _fuzzyInferenceEngine = fuzzyInferenceEngine;
        _edgeById = _graph.Edges.ToDictionary(edge => edge.Id);
    }

    public bool HasRules
    {
        get
        {
            lock (_syncRoot)
            {
                return _ruleSet is { Rules.Count: > 0 };
            }
        }
    }

    public void ReplaceRules(FuzzyRuleSet ruleSet)
    {
        ValidateRuleSet(ruleSet);

        lock (_syncRoot)
        {
            _ruleSet = ruleSet;
        }
    }

    public void Reset()
    {
        lock (_syncRoot)
        {
            _ruleSet = null;
            _adaptiveEdges.Clear();
        }
    }

    public AdaptiveEdgeState ApplyObservation(TrafficEdgeObservation observation)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(observation.ObservedSpeedKph, 0d);

        lock (_syncRoot)
        {
            if (!_edgeById.TryGetValue(observation.EdgeId, out var edge))
            {
                throw new KeyNotFoundException($"Edge '{observation.EdgeId}' was not found in the graph.");
            }

            var previousSpeed = _adaptiveEdges.TryGetValue(observation.EdgeId, out var currentState)
                ? currentState.CurrentSpeedKph
                : edge.SpeedKph;

            var alpha = _fuzzyInferenceEngine.InferAlpha(_ruleSet, observation.Features);
            var updatedSpeed = Math.Max((alpha * observation.ObservedSpeedKph) + ((1d - alpha) * previousSpeed), 1d);
            var state = new AdaptiveEdgeState(
                observation.EdgeId,
                edge.SpeedKph,
                Math.Round(updatedSpeed, 3),
                Math.Round(edge.LengthMeters / Math.Max(updatedSpeed, 1d) * 3.6d, 3),
                Math.Round(alpha, 4),
                DateTimeOffset.UtcNow,
                observation.Features);

            _adaptiveEdges[observation.EdgeId] = state;
            return state;
        }
    }

    public IReadOnlyList<AdaptiveEdgeState> ApplyObservations(IReadOnlyList<TrafficEdgeObservation> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);

        var results = new AdaptiveEdgeState[observations.Count];
        for (var index = 0; index < observations.Count; index++)
        {
            results[index] = ApplyObservation(observations[index]);
        }

        return results;
    }

    public AdaptiveEdgeState? GetEdgeState(int edgeId)
    {
        lock (_syncRoot)
        {
            return _adaptiveEdges.GetValueOrDefault(edgeId);
        }
    }

    public double ResolveTravelTimeSeconds(Edge edge, RouteCostMode costMode)
    {
        if (costMode is RouteCostMode.Base or RouteCostMode.Predicted)
        {
            return edge.TravelTimeSeconds;
        }

        lock (_syncRoot)
        {
            return _adaptiveEdges.TryGetValue(edge.Id, out var state)
                ? state.CurrentTravelTimeSeconds
                : edge.TravelTimeSeconds;
        }
    }

    public AdaptiveRoutingStatus GetStatus(int limit = 25)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        lock (_syncRoot)
        {
            var states = _adaptiveEdges.Values
                .OrderByDescending(edge => edge.UpdatedAtUtc)
                .Take(limit)
                .ToArray();

            return new AdaptiveRoutingStatus(
                _ruleSet is { Rules.Count: > 0 },
                _ruleSet?.Rules.Count ?? 0,
                _ruleSet?.FeatureWeights?.ToArray() ?? Array.Empty<double>(),
                _adaptiveEdges.Count,
                states,
                _ruleSet?.Rules
                    .Select((rule, index) => new AdaptiveFuzzyRule(
                        index + 1,
                        rule.Center.ToArray(),
                        rule.Sigma.ToArray(),
                        rule.Alpha,
                        rule.Weight))
                    .ToArray()
                    ?? Array.Empty<AdaptiveFuzzyRule>());
        }
    }

    private static void ValidateRuleSet(FuzzyRuleSet ruleSet)
    {
        ArgumentNullException.ThrowIfNull(ruleSet);

        if (ruleSet.Rules.Count == 0)
        {
            throw new InvalidOperationException("At least one fuzzy rule is required.");
        }

        if (ruleSet.FeatureWeights.Count == 0)
        {
            throw new InvalidOperationException("Feature weights are required for fuzzy inference.");
        }

        var dimension = ruleSet.FeatureWeights.Count;
        foreach (var rule in ruleSet.Rules)
        {
            if (rule.Center.Count != dimension || rule.Sigma.Count != dimension)
            {
                throw new InvalidOperationException("Each fuzzy rule must match the feature weight dimension.");
            }

            if (rule.Sigma.Any(value => value <= 0d))
            {
                throw new InvalidOperationException("Each fuzzy rule sigma must be greater than zero.");
            }

            if (rule.Alpha is < 0d or > 1d)
            {
                throw new InvalidOperationException("Each fuzzy rule alpha must stay within the [0, 1] range.");
            }
        }
    }
}
