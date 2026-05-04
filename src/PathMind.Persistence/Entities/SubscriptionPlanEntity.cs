namespace PathMind.Persistence.Entities;

public sealed class SubscriptionPlanEntity
{
    public Guid Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public decimal MonthlyPriceUsd { get; set; }

    public int MaxSavedExperiments { get; set; }

    public int MaxSavedModels { get; set; }

    public bool IsDefault { get; set; }

    public ICollection<UserSubscriptionEntity> UserSubscriptions { get; set; } = [];
}
