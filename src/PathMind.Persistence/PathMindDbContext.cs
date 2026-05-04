using Microsoft.EntityFrameworkCore;
using PathMind.Persistence.Entities;

namespace PathMind.Persistence;

public sealed class PathMindDbContext : DbContext
{
    public PathMindDbContext(DbContextOptions<PathMindDbContext> options)
        : base(options)
    {
    }

    public DbSet<AppUserEntity> Users => Set<AppUserEntity>();

    public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();

    public DbSet<SubscriptionPlanEntity> SubscriptionPlans => Set<SubscriptionPlanEntity>();

    public DbSet<UserSubscriptionEntity> UserSubscriptions => Set<UserSubscriptionEntity>();

    public DbSet<ExperimentRecordEntity> Experiments => Set<ExperimentRecordEntity>();

    public DbSet<TrainedModelEntity> TrainedModels => Set<TrainedModelEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUserEntity>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Email).HasMaxLength(320).IsRequired();
            entity.Property(user => user.NormalizedEmail).HasMaxLength(320).IsRequired();
            entity.Property(user => user.DisplayName).HasMaxLength(120).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(512).IsRequired();
            entity.HasIndex(user => user.NormalizedEmail).IsUnique();
        });

        modelBuilder.Entity<RefreshTokenEntity>(entity =>
        {
            entity.HasKey(token => token.Id);
            entity.Property(token => token.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(token => token.TokenHash).IsUnique();
            entity.HasOne(token => token.User)
                .WithMany(user => user.RefreshTokens)
                .HasForeignKey(token => token.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SubscriptionPlanEntity>(entity =>
        {
            entity.HasKey(plan => plan.Id);
            entity.Property(plan => plan.Code).HasMaxLength(40).IsRequired();
            entity.Property(plan => plan.DisplayName).HasMaxLength(120).IsRequired();
            entity.HasIndex(plan => plan.Code).IsUnique();
        });

        modelBuilder.Entity<UserSubscriptionEntity>(entity =>
        {
            entity.HasKey(subscription => subscription.Id);
            entity.HasOne(subscription => subscription.User)
                .WithMany(user => user.Subscriptions)
                .HasForeignKey(subscription => subscription.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(subscription => subscription.Plan)
                .WithMany(plan => plan.UserSubscriptions)
                .HasForeignKey(subscription => subscription.PlanId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(subscription => new { subscription.UserId, subscription.IsActive });
        });

        modelBuilder.Entity<ExperimentRecordEntity>(entity =>
        {
            entity.HasKey(experiment => experiment.Id);
            entity.Property(experiment => experiment.Name).HasMaxLength(160).IsRequired();
            entity.Property(experiment => experiment.GraphName).HasMaxLength(80).IsRequired();
            entity.Property(experiment => experiment.SummaryJson).HasColumnType("text");
            entity.HasOne(experiment => experiment.User)
                .WithMany(user => user.Experiments)
                .HasForeignKey(experiment => experiment.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrainedModelEntity>(entity =>
        {
            entity.HasKey(model => model.Id);
            entity.Property(model => model.Name).HasMaxLength(120).IsRequired();
            entity.Property(model => model.Version).HasMaxLength(40).IsRequired();
            entity.Property(model => model.ModelPath).HasMaxLength(260).IsRequired();
            entity.Property(model => model.MetadataPath).HasMaxLength(260).IsRequired();
            entity.HasIndex(model => new { model.Name, model.Version }).IsUnique();
        });
    }
}
