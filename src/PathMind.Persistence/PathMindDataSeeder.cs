using Microsoft.EntityFrameworkCore;
using PathMind.Persistence.Entities;

namespace PathMind.Persistence;

public static class PathMindDataSeeder
{
    public static async Task SeedAsync(PathMindDbContext dbContext, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.SubscriptionPlans.AnyAsync(cancellationToken))
        {
            dbContext.SubscriptionPlans.AddRange(
                new SubscriptionPlanEntity
                {
                    Id = Guid.NewGuid(),
                    Code = "free",
                    DisplayName = "Free",
                    MonthlyPriceUsd = 0m,
                    MaxSavedExperiments = 5,
                    MaxSavedModels = 1,
                    IsDefault = true
                },
                new SubscriptionPlanEntity
                {
                    Id = Guid.NewGuid(),
                    Code = "research",
                    DisplayName = "Research",
                    MonthlyPriceUsd = 19m,
                    MaxSavedExperiments = 50,
                    MaxSavedModels = 5,
                    IsDefault = false
                },
                new SubscriptionPlanEntity
                {
                    Id = Guid.NewGuid(),
                    Code = "pro",
                    DisplayName = "Pro",
                    MonthlyPriceUsd = 49m,
                    MaxSavedExperiments = 250,
                    MaxSavedModels = 20,
                    IsDefault = false
                });
        }

        if (!await dbContext.TrainedModels.AnyAsync(cancellationToken))
        {
            dbContext.TrainedModels.Add(new TrainedModelEntity
            {
                Id = Guid.NewGuid(),
                Name = "tgnn-edge-speed",
                Version = "v1",
                ModelPath = "models/tgnn-edge-speed.onnx",
                MetadataPath = "models/tgnn-edge-speed.metadata.json",
                CreatedAtUtc = DateTimeOffset.UtcNow,
                IsActive = true
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
