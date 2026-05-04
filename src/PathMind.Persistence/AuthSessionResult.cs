namespace PathMind.Persistence;

public sealed record AuthSessionResult(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAtUtc,
    AuthenticatedUserProfile User);
