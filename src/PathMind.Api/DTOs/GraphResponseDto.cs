namespace PathMind.Api.DTOs;

public sealed record GraphResponseDto(
    string GraphName,
    IReadOnlyList<GraphNodeDto> Nodes,
    IReadOnlyList<GraphEdgeDto> Edges);
