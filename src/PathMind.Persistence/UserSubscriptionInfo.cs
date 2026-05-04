namespace PathMind.Persistence;

public sealed record UserSubscriptionInfo(
    string PlanCode,
    string PlanDisplayName,
    decimal MonthlyPriceUsd,
    int MaxSavedExperiments,
    int MaxSavedModels,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    bool IsActive);
