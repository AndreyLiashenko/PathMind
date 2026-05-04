namespace PathMind.Api.DTOs;

public sealed record UserSubscriptionDto(
    string PlanCode,
    string PlanDisplayName,
    decimal MonthlyPriceUsd,
    int MaxSavedExperiments,
    int MaxSavedModels,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? ExpiresAtUtc,
    bool IsActive);
