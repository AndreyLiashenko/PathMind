using Microsoft.AspNetCore.Mvc;
using PathMind.Api.DTOs;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class FuzzyController : ControllerBase
{
    private static readonly double[] DefaultFeatureWeights = [1d, 1d, 2.5d];

    private readonly IAdaptiveEdgeWeightService _adaptiveEdgeWeightService;

    public FuzzyController(IAdaptiveEdgeWeightService adaptiveEdgeWeightService)
    {
        _adaptiveEdgeWeightService = adaptiveEdgeWeightService;
    }

    [HttpPost("rules")]
    public ActionResult<AdaptiveRoutingStatusDto> ReplaceRules([FromBody] FuzzyRuleSetRequestDto request)
    {
        try
        {
            _adaptiveEdgeWeightService.ReplaceRules(ToRuleSet(request));
            return Ok(ToDto(_adaptiveEdgeWeightService.GetStatus()));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The fuzzy rule set is invalid.",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("edge-updates")]
    public ActionResult<AdaptiveRoutingStatusDto> ApplyEdgeUpdates([FromBody] ApplyAdaptiveTrafficRequestDto request)
    {
        try
        {
            _adaptiveEdgeWeightService.ApplyObservations(request.Observations.Select(ToObservation).ToArray());
            return Ok(ToDto(_adaptiveEdgeWeightService.GetStatus()));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "The adaptive edge update references an unknown edge.",
                Detail = exception.Message
            });
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The adaptive edge update is invalid.",
                Detail = exception.Message
            });
        }
    }

    [HttpGet("status")]
    public ActionResult<AdaptiveRoutingStatusDto> GetStatus([FromQuery] int limit = 25)
    {
        try
        {
            return Ok(ToDto(_adaptiveEdgeWeightService.GetStatus(limit)));
        }
        catch (ArgumentOutOfRangeException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The fuzzy status query is invalid.",
                Detail = exception.Message
            });
        }
    }

    private static AdaptiveRoutingStatusDto ToDto(AdaptiveRoutingStatus status) =>
        new(
            status.HasRules,
            status.RuleCount,
            status.FeatureWeights,
            status.UpdatedEdgeCount,
            status.Edges
                .Select(edge => new AdaptiveEdgeStateDto(
                    edge.EdgeId,
                    edge.BaseSpeedKph,
                    edge.CurrentSpeedKph,
                    edge.CurrentTravelTimeSeconds,
                    edge.LastAlpha,
                    edge.UpdatedAtUtc,
                    edge.Features.SpeedEfficiency,
                    edge.Features.LoadFactor,
                    edge.Features.TrafficTrend))
                .ToArray(),
            status.Rules
                .Select(rule => new AdaptiveFuzzyRuleDto(
                    rule.RuleId,
                    rule.Center,
                    rule.Sigma,
                    rule.Alpha,
                    rule.Weight))
                .ToArray());

    private static FuzzyRuleSet ToRuleSet(FuzzyRuleSetRequestDto request)
    {
        if (request.Centers.Length != request.Sigmas.Length || request.Centers.Length != request.Alphas.Length)
        {
            throw new InvalidOperationException("Centers, sigmas, and alphas must contain the same number of fuzzy rules.");
        }

        if (request.Weights is { Length: > 0 } && request.Weights.Length != request.Centers.Length)
        {
            throw new InvalidOperationException("Weights must contain the same number of entries as the fuzzy rules.");
        }

        var featureWeights = request.FeatureWeights is { Length: > 0 }
            ? request.FeatureWeights
            : DefaultFeatureWeights;
        var rules = new List<FuzzyRule>(request.Centers.Length);

        for (var index = 0; index < request.Centers.Length; index++)
        {
            rules.Add(new FuzzyRule(
                request.Centers[index],
                request.Sigmas[index],
                request.Alphas[index],
                request.Weights is { Length: > 0 } ? request.Weights[index] : 0d));
        }

        return new FuzzyRuleSet(
            request.Timestamp ?? DateTimeOffset.UtcNow,
            rules,
            featureWeights);
    }

    private static TrafficEdgeObservation ToObservation(TrafficEdgeObservationDto dto) =>
        new(
            dto.EdgeId,
            dto.SpeedKph,
            new FuzzyFeatureVector(
                dto.SpeedEfficiency,
                dto.LoadFactor,
                dto.TrafficTrend));
}
