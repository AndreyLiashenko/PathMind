using Microsoft.AspNetCore.Mvc;
using PathMind.Api.DTOs;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class MlController : ControllerBase
{
    private readonly IEdgeSpeedPredictionService _edgeSpeedPredictionService;
    private readonly INodeTgnnPredictionService _nodeTgnnPredictionService;

    public MlController(
        IEdgeSpeedPredictionService edgeSpeedPredictionService,
        INodeTgnnPredictionService nodeTgnnPredictionService)
    {
        _edgeSpeedPredictionService = edgeSpeedPredictionService;
        _nodeTgnnPredictionService = nodeTgnnPredictionService;
    }

    [HttpGet("status")]
    public ActionResult<MlModelStatusDto> GetStatus([FromQuery] int limit = 25)
    {
        try
        {
            return Ok(ToDto(_edgeSpeedPredictionService.GetStatus(limit)));
        }
        catch (ArgumentOutOfRangeException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The ML status query is invalid.",
                Detail = exception.Message
            });
        }
    }

    [HttpGet("tgnn/status")]
    public ActionResult<NodeTgnnModelStatusDto> GetTgnnStatus()
    {
        var status = _nodeTgnnPredictionService.GetStatus();
        return Ok(new NodeTgnnModelStatusDto(
            status.IsModelLoaded,
            status.IsGraphCompatible,
            status.IsReady,
            status.ModelPath,
            status.MetadataPath,
            status.ExpectedGraphName,
            status.WindowSize,
            status.BufferedTimesteps,
            status.NodeCount,
            status.LastProcessedTick,
            status.LastObservationAtUtc,
            status.ForecastStepSeconds,
            status.CachedTimeStepCount,
            status.LastCachedTimeStep,
            status.FeatureNames,
            status.PredictedNodeCount));
    }

    private static MlModelStatusDto ToDto(MlModelStatus status) =>
        new(
            status.IsModelLoaded,
            status.ModelPath,
            status.MetadataPath,
            status.FeatureNames,
            status.Edges
                .Select(edge => new PredictedEdgeStateDto(
                    edge.EdgeId,
                    edge.BaseSpeedKph,
                    edge.SeedSpeedKph,
                    edge.PredictedSpeedKph,
                    edge.PredictedTravelTimeSeconds,
                    edge.PredictedAtUtc))
                .ToArray());
}
