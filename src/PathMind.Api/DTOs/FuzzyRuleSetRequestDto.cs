using System.ComponentModel.DataAnnotations;

namespace PathMind.Api.DTOs;

public sealed class FuzzyRuleSetRequestDto
{
    public DateTimeOffset? Timestamp { get; init; }

    [Required]
    public double[][] Centers { get; init; } = [];

    [Required]
    public double[][] Sigmas { get; init; } = [];

    [Required]
    public double[] Alphas { get; init; } = [];

    public double[]? Weights { get; init; }

    public double[]? FeatureWeights { get; init; }
}
