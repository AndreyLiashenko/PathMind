namespace PathMind.Api.DTOs;

public sealed record AuthUserDto(
    Guid Id,
    string Email,
    string DisplayName,
    DateTimeOffset CreatedAtUtc,
    UserSubscriptionDto? Subscription);
