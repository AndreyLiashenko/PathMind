namespace PathMind.Persistence;

public interface IAuthService
{
    Task<AuthSessionResult> RegisterAsync(string email, string displayName, string password, CancellationToken cancellationToken = default);

    Task<AuthSessionResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    Task<AuthSessionResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task<AuthenticatedUserProfile?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
