using Microsoft.EntityFrameworkCore;
using PathMind.Persistence.Entities;

namespace PathMind.Persistence;

public sealed class AuthService : IAuthService
{
    private readonly PathMindDbContext _dbContext;
    private readonly PasswordHashingService _passwordHashingService;
    private readonly JwtTokenService _jwtTokenService;
    private readonly JwtOptions _jwtOptions;

    public AuthService(
        PathMindDbContext dbContext,
        PasswordHashingService passwordHashingService,
        JwtTokenService jwtTokenService,
        JwtOptions jwtOptions)
    {
        _dbContext = dbContext;
        _passwordHashingService = passwordHashingService;
        _jwtTokenService = jwtTokenService;
        _jwtOptions = jwtOptions;
    }

    public async Task<AuthSessionResult> RegisterAsync(string email, string displayName, string password, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        if (await _dbContext.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            throw new InvalidOperationException("A user with this email already exists.");
        }

        var defaultPlan = await _dbContext.SubscriptionPlans
            .SingleAsync(plan => plan.IsDefault, cancellationToken);
        var user = new AppUserEntity
        {
            Id = Guid.NewGuid(),
            Email = email.Trim(),
            NormalizedEmail = normalizedEmail,
            DisplayName = displayName.Trim(),
            PasswordHash = _passwordHashingService.HashPassword(password),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        var subscription = new UserSubscriptionEntity
        {
            Id = Guid.NewGuid(),
            User = user,
            Plan = defaultPlan,
            StartedAtUtc = DateTimeOffset.UtcNow,
            IsActive = true
        };

        _dbContext.Users.Add(user);
        _dbContext.UserSubscriptions.Add(subscription);

        var session = await CreateSessionAsync(user, subscription, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<AuthSessionResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(email);
        var user = await _dbContext.Users
            .Include(entity => entity.Subscriptions.Where(subscription => subscription.IsActive))
                .ThenInclude(subscription => subscription.Plan)
            .SingleOrDefaultAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken)
            ?? throw new InvalidOperationException("The email or password is incorrect.");

        if (!_passwordHashingService.Verify(password, user.PasswordHash))
        {
            throw new InvalidOperationException("The email or password is incorrect.");
        }

        var subscription = user.Subscriptions.SingleOrDefault(subscription => subscription.IsActive);
        var session = await CreateSessionAsync(user, subscription, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<AuthSessionResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var refreshTokenHash = _passwordHashingService.HashToken(refreshToken);
        var tokenEntity = await _dbContext.RefreshTokens
            .Include(token => token.User)
                .ThenInclude(user => user.Subscriptions.Where(subscription => subscription.IsActive))
                    .ThenInclude(subscription => subscription.Plan)
            .SingleOrDefaultAsync(token => token.TokenHash == refreshTokenHash, cancellationToken)
            ?? throw new InvalidOperationException("The refresh token is invalid.");

        if (tokenEntity.RevokedAtUtc is not null || tokenEntity.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            throw new InvalidOperationException("The refresh token is expired or revoked.");
        }

        tokenEntity.RevokedAtUtc = DateTimeOffset.UtcNow;

        var subscription = tokenEntity.User.Subscriptions.SingleOrDefault(subscription => subscription.IsActive);
        var session = await CreateSessionAsync(tokenEntity.User, subscription, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<AuthenticatedUserProfile?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .Include(entity => entity.Subscriptions.Where(subscription => subscription.IsActive))
                .ThenInclude(subscription => subscription.Plan)
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

        return user is null
            ? null
            : ToProfile(user, user.Subscriptions.SingleOrDefault(subscription => subscription.IsActive));
    }

    private async Task<AuthSessionResult> CreateSessionAsync(AppUserEntity user, UserSubscriptionEntity? subscription, CancellationToken cancellationToken)
    {
        var refreshToken = _passwordHashingService.GenerateToken();
        var refreshEntity = new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            User = user,
            TokenHash = _passwordHashingService.HashToken(refreshToken),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            ExpiresAtUtc = DateTimeOffset.UtcNow.AddDays(_jwtOptions.RefreshTokenDays)
        };

        _dbContext.RefreshTokens.Add(refreshEntity);

        var (accessToken, expiresAtUtc) = _jwtTokenService.CreateAccessToken(user, subscription);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AuthSessionResult(
            accessToken,
            refreshToken,
            expiresAtUtc,
            ToProfile(user, subscription));
    }

    private static AuthenticatedUserProfile ToProfile(AppUserEntity user, UserSubscriptionEntity? subscription) =>
        new(
            user.Id,
            user.Email,
            user.DisplayName,
            user.CreatedAtUtc,
            subscription is null
                ? null
                : new UserSubscriptionInfo(
                    subscription.Plan.Code,
                    subscription.Plan.DisplayName,
                    subscription.Plan.MonthlyPriceUsd,
                    subscription.Plan.MaxSavedExperiments,
                    subscription.Plan.MaxSavedModels,
                    subscription.StartedAtUtc,
                    subscription.ExpiresAtUtc,
                    subscription.IsActive));

    private static string NormalizeEmail(string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        return email.Trim().ToUpperInvariant();
    }
}
