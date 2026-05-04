namespace PathMind.Persistence.Entities;

public sealed class AppUserEntity
{
    public Guid Id { get; set; }

    public string Email { get; set; } = string.Empty;

    public string NormalizedEmail { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public ICollection<RefreshTokenEntity> RefreshTokens { get; set; } = [];

    public ICollection<UserSubscriptionEntity> Subscriptions { get; set; } = [];

    public ICollection<ExperimentRecordEntity> Experiments { get; set; } = [];
}
