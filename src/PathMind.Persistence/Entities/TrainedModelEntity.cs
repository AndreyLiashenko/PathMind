namespace PathMind.Persistence.Entities;

public sealed class TrainedModelEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Version { get; set; } = string.Empty;

    public string ModelPath { get; set; } = string.Empty;

    public string MetadataPath { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public bool IsActive { get; set; }
}
