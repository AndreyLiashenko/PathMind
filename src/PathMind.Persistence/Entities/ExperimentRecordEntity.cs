using PathMind.Core.Enums;

namespace PathMind.Persistence.Entities;

public sealed class ExperimentRecordEntity
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string GraphName { get; set; } = string.Empty;

    public RoutingMethod RoutingMethod { get; set; }

    public RouteCostMode CostMode { get; set; }

    public string SummaryJson { get; set; } = "{}";

    public DateTimeOffset CreatedAtUtc { get; set; }

    public AppUserEntity User { get; set; } = null!;
}
