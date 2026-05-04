namespace PathMind.Api.DTOs;

public sealed class ImportGraphRequestDto
{
    public IFormFile? File { get; init; }

    public string? GraphName { get; init; }

    public string? DisplayName { get; init; }

    public string? Description { get; init; }

    public bool ActivateAfterImport { get; init; } = true;
}
