using Microsoft.EntityFrameworkCore;
using PathMind.Persistence.Entities;

namespace PathMind.Persistence.Tests;

public sealed class SubscriptionServiceTests
{
    [Fact]
    public async Task ActivatePlanAsync_ShouldReplaceActivePlan()
    {
        await using var dbContext = CreateDbContext();
        await PathMindDataSeeder.SeedAsync(dbContext);

        var user = new AppUserEntity
        {
            Id = Guid.NewGuid(),
            Email = "plan@pathmind.local",
            NormalizedEmail = "PLAN@PATHMIND.LOCAL",
            DisplayName = "Plan User",
            PasswordHash = "hash",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        var freePlan = await dbContext.SubscriptionPlans.SingleAsync(plan => plan.Code == "free");
        dbContext.Users.Add(user);
        dbContext.UserSubscriptions.Add(new UserSubscriptionEntity
        {
            Id = Guid.NewGuid(),
            User = user,
            Plan = freePlan,
            StartedAtUtc = DateTimeOffset.UtcNow.AddDays(-1),
            IsActive = true
        });
        await dbContext.SaveChangesAsync();

        var service = new SubscriptionService(dbContext);
        var activated = await service.ActivatePlanAsync(user.Id, "research");

        Assert.Equal("research", activated.PlanCode);
        Assert.True(activated.IsActive);
        Assert.Single(await dbContext.UserSubscriptions.Where(subscription => subscription.IsActive).ToListAsync());
    }

    private static PathMindDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<PathMindDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        return new PathMindDbContext(options);
    }
}
