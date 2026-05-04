namespace PathMind.Api.DTOs;

public sealed record SubscriptionPlanDto(
    string Code,
    string DisplayName,
    decimal MonthlyPriceUsd,
    int MaxSavedExperiments,
    int MaxSavedModels,
    bool IsDefault);
