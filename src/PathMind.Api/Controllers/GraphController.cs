using Microsoft.AspNetCore.Mvc;
using PathMind.Api.DTOs;
using PathMind.Core.Interfaces;
using PathMind.FuzzyAdaptive;
using PathMind.Core.Models.Messaging;
using PathMind.Graph;

namespace PathMind.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class GraphController : ControllerBase
{
    private readonly IRoadGraph _graph;
    private readonly IGraphCatalog _graphCatalog;
    private readonly OsmGraphImportService _graphImportService;
    private readonly IMessageBus _messageBus;
    private readonly IAdaptiveEdgeWeightService _adaptiveEdgeWeightService;

    public GraphController(
        IRoadGraph graph,
        IGraphCatalog graphCatalog,
        OsmGraphImportService graphImportService,
        IMessageBus messageBus,
        IAdaptiveEdgeWeightService adaptiveEdgeWeightService)
    {
        _graph = graph;
        _graphCatalog = graphCatalog;
        _graphImportService = graphImportService;
        _messageBus = messageBus;
        _adaptiveEdgeWeightService = adaptiveEdgeWeightService;
    }

    [HttpGet]
    public ActionResult<GraphResponseDto> GetGraph()
    {
        _graphCatalog.RefreshActiveGraph();
        var nodes = _graph.Nodes
            .Select(node => new GraphNodeDto(
                node.Id,
                node.Name,
                node.Coordinate.Latitude,
                node.Coordinate.Longitude))
            .ToArray();

        var edges = _graph.Edges
            .Select(edge => new GraphEdgeDto(
                edge.Id,
                edge.SourceId,
                edge.TargetId,
                edge.LengthMeters,
                edge.SpeedKph,
                edge.TravelTimeSeconds,
                edge.RoadClass))
            .ToArray();

        return Ok(new GraphResponseDto(_graphCatalog.ActiveGraphName, nodes, edges));
    }

    [HttpGet("available")]
    public ActionResult<IReadOnlyList<AvailableGraphDto>> GetAvailableGraphs()
    {
        _graphCatalog.RefreshActiveGraph();
        var graphs = _graphCatalog.GetAvailableGraphs()
            .Select(graph => new AvailableGraphDto(
                graph.Name,
                graph.DisplayName,
                graph.Description,
                graph.NodeCount,
                graph.EdgeCount,
                graph.IsActive))
            .ToArray();

        return Ok(graphs);
    }

    [HttpPost("load/{graphName}")]
    public async Task<ActionResult<LoadGraphResponseDto>> LoadGraph(string graphName)
    {
        try
        {
            var graph = _graphCatalog.LoadGraph(graphName);
            _adaptiveEdgeWeightService.Reset();
            await _messageBus.PublishAsync(
                MessageTopics.GraphLoaded,
                new GraphLoadedMessage(
                    graph.Name,
                    graph.NodeCount,
                    graph.EdgeCount,
                    DateTimeOffset.UtcNow));

            return Ok(new LoadGraphResponseDto(
                graph.Name,
                graph.DisplayName,
                graph.NodeCount,
                graph.EdgeCount));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "The requested graph was not found.",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("import")]
    [RequestSizeLimit(200_000_000)]
    public async Task<ActionResult<ImportGraphResponseDto>> ImportGraph(
        [FromForm] ImportGraphRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request.File is null || request.File.Length <= 0)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "A graph file is required.",
                Detail = "Upload a non-empty .osm/.xml or .graphml file."
            });
        }

        try
        {
            await using var stream = request.File.OpenReadStream();
            var importedGraph = await _graphImportService.ImportAsync(
                stream,
                request.File.FileName,
                new GraphImportOptions(
                    request.GraphName,
                    request.DisplayName,
                    request.Description,
                    request.ActivateAfterImport),
                cancellationToken);

            var metadata = request.ActivateAfterImport
                ? _graphCatalog.LoadGraph(importedGraph.Metadata.Name)
                : importedGraph.Metadata;

            if (request.ActivateAfterImport)
            {
                _adaptiveEdgeWeightService.Reset();
                await _messageBus.PublishAsync(
                    MessageTopics.GraphLoaded,
                    new GraphLoadedMessage(
                        metadata.Name,
                        metadata.NodeCount,
                        metadata.EdgeCount,
                        DateTimeOffset.UtcNow),
                    cancellationToken);
            }

            return Ok(new ImportGraphResponseDto(
                metadata.Name,
                metadata.DisplayName,
                metadata.Description,
                metadata.NodeCount,
                metadata.EdgeCount,
                request.ActivateAfterImport));
        }
        catch (Exception exception) when (
            exception is NotSupportedException or
            InvalidOperationException or
            FormatException)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The uploaded graph could not be imported.",
                Detail = exception.Message
            });
        }
    }

    [HttpGet("stats")]
    public ActionResult<GraphStatsDto> GetStats()
    {
        _graphCatalog.RefreshActiveGraph();
        var stats = _graph.GetStats();

        return Ok(new GraphStatsDto(
            _graphCatalog.ActiveGraphName,
            stats.NodeCount,
            stats.EdgeCount,
            stats.MinSpeedKph,
            stats.MaxSpeedKph,
            stats.AverageSpeedKph));
    }
}
