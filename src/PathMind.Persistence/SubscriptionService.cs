using Microsoft.EntityFrameworkCore;
using PathMind.Persistence.Entities;

namespace PathMind.Persistence;

public sealed class SubscriptionService : ISubscriptionService
{
    private readonly PathMindDbContext _dbContext;

    public SubscriptionService(PathMindDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<SubscriptionPlanInfo>> GetPlansAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.SubscriptionPlans
            .OrderBy(plan => plan.MonthlyPriceUsd)
            .Select(plan => new SubscriptionPlanInfo(
                plan.Code,
                plan.DisplayName,
                plan.MonthlyPriceUsd,
                plan.MaxSavedExperiments,
                plan.MaxSavedModels,
                plan.IsDefault))
            .ToArrayAsync(cancellationToken);

    public async Task<UserSubscriptionInfo?> GetCurrentSubscriptionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var subscription = await _dbContext.UserSubscriptions
            .Include(entity => entity.Plan)
            .SingleOrDefaultAsync(subscription => subscription.UserId == userId && subscription.IsActive, cancellationToken);

        return subscription is null
            ? null
            : ToInfo(subscription);
    }

    public async Task<UserSubscriptionInfo> ActivatePlanAsync(Guid userId, string planCode, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.SingleOrDefaultAsync(entity => entity.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException("The requested user was not found.");
        var normalizedCode = NormalizePlanCode(planCode);
        var plan = await _dbContext.SubscriptionPlans
            .SingleOrDefaultAsync(entity => entity.Code == normalizedCode, cancellationToken)
            ?? throw new KeyNotFoundException("The requested subscription plan was not found.");

        var activeSubscriptions = await _dbContext.UserSubscriptions
            .Where(subscription => subscription.UserId == user.Id && subscription.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var subscription in activeSubscriptions)
        {
            subscription.IsActive = false;
            subscription.ExpiresAtUtc = DateTimeOffset.UtcNow;
        }

        var newSubscription = new UserSubscriptionEntity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PlanId = plan.Id,
            Plan = plan,
            StartedAtUtc = DateTimeOffset.UtcNow,
            IsActive = true
        };

        _dbContext.UserSubscriptions.Add(newSubscription);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToInfo(newSubscription);
    }

    private static UserSubscriptionInfo ToInfo(UserSubscriptionEntity subscription) =>
        new(
            subscription.Plan.Code,
            subscription.Plan.DisplayName,
            subscription.Plan.MonthlyPriceUsd,
            subscription.Plan.MaxSavedExperiments,
            subscription.Plan.MaxSavedModels,
            subscription.StartedAtUtc,
            subscription.ExpiresAtUtc,
            subscription.IsActive);

    private static string NormalizePlanCode(string planCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(planCode);
        return planCode.Trim().ToLowerInvariant();
    }
}
