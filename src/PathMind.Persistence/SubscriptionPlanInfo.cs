namespace PathMind.Persistence;

public sealed record SubscriptionPlanInfo(
    string Code,
    string DisplayName,
    decimal MonthlyPriceUsd,
    int MaxSavedExperiments,
    int MaxSavedModels,
    bool IsDefault);
