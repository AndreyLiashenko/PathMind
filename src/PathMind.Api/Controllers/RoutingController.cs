using Microsoft.AspNetCore.Mvc;
using PathMind.Api.DTOs;
using PathMind.Core.Enums;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;
using PathMind.Core.Models.Messaging;

namespace PathMind.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class RoutingController : ControllerBase
{
    private readonly IRoutingEngine _routingEngine;
    private readonly IGraphCatalog _graphCatalog;
    private readonly IMessageBus _messageBus;

    public RoutingController(IRoutingEngine routingEngine, IGraphCatalog graphCatalog, IMessageBus messageBus)
    {
        _routingEngine = routingEngine;
        _graphCatalog = graphCatalog;
        _messageBus = messageBus;
    }

    [HttpPost("find")]
    public async Task<ActionResult<RouteResponseDto>> FindRoute([FromBody] FindRouteRequestDto request)
    {
        try
        {
            _graphCatalog.RefreshActiveGraph();
            var heuristic = NormalizeHeuristic(request.Algorithm, request.Heuristic);
            var costMode = NormalizeCostMode(request.Algorithm, request.CostMode);
            await _messageBus.PublishAsync(
                MessageTopics.RoutingRequested,
                new RoutingRequestedMessage(
                    request.Source,
                    request.Target,
                    request.Algorithm,
                    heuristic,
                    costMode,
                    _graphCatalog.ActiveGraphName,
                    DateTimeOffset.UtcNow));

            var result = _routingEngine.FindRoute(request.Source, request.Target, request.Algorithm, heuristic, costMode);
            var response = ToRouteResponse(request.Source, request.Target, result);

            await _messageBus.PublishAsync(
                MessageTopics.RoutingCompleted,
                new RouteCalculatedMessage(
                    request.Source,
                    request.Target,
                    response.Algorithm,
                    response.Heuristic,
                    response.CostMode,
                    _graphCatalog.ActiveGraphName,
                    response.Path,
                    response.TotalDistanceMeters,
                    response.TotalEtaSeconds,
                    response.NodesExplored,
                    response.SearchTimeMs,
                    DateTimeOffset.UtcNow));

            return Ok(response);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Route request references an unknown node.",
                Detail = exception.Message
            });
        }
        catch (NotSupportedException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The requested routing method is not available yet.",
                Detail = exception.Message
            });
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The requested route could not be calculated.",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("compare")]
    public async Task<ActionResult<RouteComparisonResponseDto>> CompareRoutes([FromBody] CompareRoutesRequestDto request)
    {
        try
        {
            _graphCatalog.RefreshActiveGraph();
            var heuristic = NormalizeHeuristic(RoutingMethod.AStar, request.Heuristic);
            var costMode = NormalizeCostMode(RoutingMethod.AStarTgnn, request.CostMode);
            var dijkstra = _routingEngine.FindRoute(
                request.Source,
                request.Target,
                RoutingMethod.Dijkstra,
                HeuristicType.None,
                costMode);

            var aStar = _routingEngine.FindRoute(
                request.Source,
                request.Target,
                RoutingMethod.AStar,
                heuristic,
                costMode);
            var aStarTgnn = _routingEngine.FindRoute(
                request.Source,
                request.Target,
                RoutingMethod.AStarTgnn,
                HeuristicType.Tgnn,
                costMode);

            var response = new RouteComparisonResponseDto(
                ToRouteResponse(request.Source, request.Target, dijkstra),
                ToRouteResponse(request.Source, request.Target, aStar),
                ToRouteResponse(request.Source, request.Target, aStarTgnn),
                costMode,
                CalculateReduction(dijkstra.NodesExplored, aStar.NodesExplored),
                CalculateReduction(dijkstra.SearchTimeMs, aStar.SearchTimeMs),
                CalculateReduction(dijkstra.NodesExplored, aStarTgnn.NodesExplored),
                CalculateReduction(dijkstra.SearchTimeMs, aStarTgnn.SearchTimeMs));

            await _messageBus.PublishAsync(
                MessageTopics.RoutingCompared,
                new RouteComparisonCompletedMessage(
                    request.Source,
                    request.Target,
                    heuristic,
                    costMode,
                    _graphCatalog.ActiveGraphName,
                    response.Dijkstra.Path,
                    response.AStar.Path,
                    response.AStarTgnn.Path,
                    response.Dijkstra.NodesExplored,
                    response.AStar.NodesExplored,
                    response.AStarTgnn.NodesExplored,
                    response.AStarNodeReductionPercent,
                    response.AStarSearchTimeReductionPercent,
                    response.AStarTgnnNodeReductionPercent,
                    response.AStarTgnnSearchTimeReductionPercent,
                    DateTimeOffset.UtcNow));

            return Ok(response);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Route request references an unknown node.",
                Detail = exception.Message
            });
        }
        catch (NotSupportedException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The requested routing method is not available yet.",
                Detail = exception.Message
            });
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The requested route could not be calculated.",
                Detail = exception.Message
            });
        }
    }

    private static HeuristicType NormalizeHeuristic(RoutingMethod algorithm, HeuristicType heuristic) =>
        algorithm switch
        {
            RoutingMethod.Dijkstra => HeuristicType.None,
            RoutingMethod.AStarTgnn => HeuristicType.Tgnn,
            RoutingMethod.AStar when heuristic == HeuristicType.None => HeuristicType.Euclidean,
            _ => heuristic
        };

    private static RouteCostMode NormalizeCostMode(RoutingMethod algorithm, RouteCostMode costMode) =>
        algorithm == RoutingMethod.AStarTgnn ? RouteCostMode.Adaptive : costMode;

    private static RouteResponseDto ToRouteResponse(int source, int target, RouteSearchResult result) =>
        new(
            source,
            target,
            result.Algorithm,
            result.Heuristic,
            result.CostMode,
            result.Route.NodePath,
            result.Route.TotalDistanceMeters,
            result.Route.TotalEtaSeconds,
            result.NodesExplored,
            result.ExploredNodeIds,
            result.SearchTimeMs);

    private static double CalculateReduction(double baseline, double candidate)
    {
        if (baseline <= 0d)
        {
            return 0d;
        }

        return Math.Round((1d - (candidate / baseline)) * 100d, 2);
    }
}
