namespace PathMind.Core.Models;

public sealed record AvailableGraph(
    string Name,
    string DisplayName,
    string Description,
    int NodeCount,
    int EdgeCount,
    bool IsActive);
