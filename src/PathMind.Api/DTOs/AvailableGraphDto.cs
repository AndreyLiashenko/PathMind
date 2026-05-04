namespace PathMind.Api.DTOs;

public sealed record AvailableGraphDto(
    string Name,
    string DisplayName,
    string Description,
    int NodeCount,
    int EdgeCount,
    bool IsActive);
