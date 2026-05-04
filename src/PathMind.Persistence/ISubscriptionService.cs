namespace PathMind.Persistence;

public interface ISubscriptionService
{
    Task<IReadOnlyList<SubscriptionPlanInfo>> GetPlansAsync(CancellationToken cancellationToken = default);

    Task<UserSubscriptionInfo?> GetCurrentSubscriptionAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<UserSubscriptionInfo> ActivatePlanAsync(Guid userId, string planCode, CancellationToken cancellationToken = default);
}
