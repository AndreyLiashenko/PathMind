namespace PathMind.Api.DTOs;

public sealed record LoadGraphResponseDto(
    string GraphName,
    string DisplayName,
    int NodeCount,
    int EdgeCount);
