using Microsoft.EntityFrameworkCore;
using PathMind.Persistence.Entities;

namespace PathMind.Persistence.Tests;

public sealed class AuthServiceTests
{
    [Fact]
    public async Task RegisterAsync_ShouldCreateUserAndAssignDefaultPlan()
    {
        await using var dbContext = CreateDbContext();
        await PathMindDataSeeder.SeedAsync(dbContext);
        var service = CreateAuthService(dbContext);

        var session = await service.RegisterAsync("demo@pathmind.local", "Demo User", "P@thMind123!");

        Assert.Equal("demo@pathmind.local", session.User.Email);
        Assert.NotEmpty(session.AccessToken);
        Assert.NotEmpty(session.RefreshToken);
        Assert.Equal("free", session.User.Subscription?.PlanCode);
        Assert.True(await dbContext.Users.AnyAsync(user => user.Email == "demo@pathmind.local"));
    }

    [Fact]
    public async Task RefreshAsync_ShouldRotateRefreshToken()
    {
        await using var dbContext = CreateDbContext();
        await PathMindDataSeeder.SeedAsync(dbContext);
        var service = CreateAuthService(dbContext);
        var session = await service.RegisterAsync("refresh@pathmind.local", "Refresh User", "P@thMind123!");

        var refreshed = await service.RefreshAsync(session.RefreshToken);

        Assert.NotEqual(session.RefreshToken, refreshed.RefreshToken);
        Assert.NotEmpty(refreshed.AccessToken);
        Assert.Equal(2, await dbContext.RefreshTokens.CountAsync());
        Assert.Single(await dbContext.RefreshTokens.Where(token => token.RevokedAtUtc != null).ToListAsync());
    }

    private static PathMindDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<PathMindDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        return new PathMindDbContext(options);
    }

    private static AuthService CreateAuthService(PathMindDbContext dbContext)
    {
        var jwtOptions = new JwtOptions();
        var hasher = new PasswordHashingService();
        var tokenService = new JwtTokenService(jwtOptions);

        return new AuthService(dbContext, hasher, tokenService, jwtOptions);
    }
}
