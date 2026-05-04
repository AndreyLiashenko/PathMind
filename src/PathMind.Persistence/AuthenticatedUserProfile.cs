namespace PathMind.Persistence;

public sealed record AuthenticatedUserProfile(
    Guid Id,
    string Email,
    string DisplayName,
    DateTimeOffset CreatedAtUtc,
    UserSubscriptionInfo? Subscription);
