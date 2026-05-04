namespace PathMind.Persistence.Entities;

public sealed class UserSubscriptionEntity
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid PlanId { get; set; }

    public DateTimeOffset StartedAtUtc { get; set; }

    public DateTimeOffset? ExpiresAtUtc { get; set; }

    public bool IsActive { get; set; }

    public AppUserEntity User { get; set; } = null!;

    public SubscriptionPlanEntity Plan { get; set; } = null!;
}
