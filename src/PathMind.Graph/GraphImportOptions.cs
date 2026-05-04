namespace PathMind.Graph;

public sealed record GraphImportOptions(
    string? GraphName,
    string? DisplayName,
    string? Description,
    bool ActivateAfterImport = true);
