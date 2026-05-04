namespace PathMind.Api.DTOs;

public sealed record ImportGraphResponseDto(
    string GraphName,
    string DisplayName,
    string Description,
    int NodeCount,
    int EdgeCount,
    bool IsActive);
