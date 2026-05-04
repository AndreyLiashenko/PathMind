namespace PathMind.Persistence;

public sealed class JwtOptions
{
    public string Issuer { get; init; } = "PathMind.Api";

    public string Audience { get; init; } = "PathMind.Client";

    public string SigningKey { get; init; } = "PathMindDevelopmentSigningKey-ReplaceForProduction-123456";

    public int AccessTokenMinutes { get; init; } = 60;

    public int RefreshTokenDays { get; init; } = 14;
}
