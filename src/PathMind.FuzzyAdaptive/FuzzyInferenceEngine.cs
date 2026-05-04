using PathMind.Core.Models;

namespace PathMind.FuzzyAdaptive;

public sealed class FuzzyInferenceEngine
{
    private static readonly double[] DefaultFeatureWeights = [1d, 1d, 2.5d];

    public double InferAlpha(FuzzyRuleSet? ruleSet, FuzzyFeatureVector features)
    {
        if (ruleSet is null || ruleSet.Rules.Count == 0)
        {
            return 0.7d;
        }

        var featureValues = features.AsArray();
        var weights = ruleSet.FeatureWeights.Count == 0
            ? DefaultFeatureWeights
            : ruleSet.FeatureWeights.ToArray();

        double weightedMemberships = 0d;
        double totalMembership = 0d;

        foreach (var rule in ruleSet.Rules)
        {
            var membership = ComputeMembership(rule, featureValues, weights);
            weightedMemberships += membership * rule.Alpha;
            totalMembership += membership;
        }

        if (totalMembership < 1e-10d)
        {
            return 0.9d;
        }

        return Math.Clamp(weightedMemberships / totalMembership, 0.01d, 0.99d);
    }

    private static double ComputeMembership(FuzzyRule rule, IReadOnlyList<double> features, IReadOnlyList<double> weights)
    {
        double exponent = 0d;

        for (var index = 0; index < features.Count; index++)
        {
            var sigma = Math.Max(rule.Sigma[index], 0.01d);
            var diff = (features[index] - rule.Center[index]) * weights[index];
            exponent += Math.Pow(diff / sigma, 2d);
        }

        return Math.Exp(-0.5d * exponent);
    }
}
