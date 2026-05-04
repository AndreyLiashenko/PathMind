using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PathMind.Api.DTOs;
using PathMind.Persistence;

namespace PathMind.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var session = await _authService.RegisterAsync(request.Email, request.DisplayName, request.Password, cancellationToken);
            return Ok(ToDto(session));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Registration failed.",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var session = await _authService.LoginAsync(request.Email, request.Password, cancellationToken);
            return Ok(ToDto(session));
        }
        catch (InvalidOperationException exception)
        {
            return Unauthorized(new ProblemDetails
            {
                Title = "Login failed.",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponseDto>> Refresh([FromBody] RefreshTokenRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var session = await _authService.RefreshAsync(request.RefreshToken, cancellationToken);
            return Ok(ToDto(session));
        }
        catch (InvalidOperationException exception)
        {
            return Unauthorized(new ProblemDetails
            {
                Title = "Refresh token failed.",
                Detail = exception.Message
            });
        }
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<AuthUserDto>> Me(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var user = await _authService.GetCurrentUserAsync(userId, cancellationToken);
        return user is null ? NotFound() : Ok(ToUserDto(user));
    }

    private Guid GetUserId()
    {
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(rawUserId, out var userId)
            ? userId
            : throw new InvalidOperationException("The current JWT token does not contain a valid user id.");
    }

    private static AuthResponseDto ToDto(AuthSessionResult session) =>
        new(
            session.AccessToken,
            session.RefreshToken,
            session.ExpiresAtUtc,
            ToUserDto(session.User));

    private static AuthUserDto ToUserDto(AuthenticatedUserProfile profile) =>
        new(
            profile.Id,
            profile.Email,
            profile.DisplayName,
            profile.CreatedAtUtc,
            profile.Subscription is null
                ? null
                : new UserSubscriptionDto(
                    profile.Subscription.PlanCode,
                    profile.Subscription.PlanDisplayName,
                    profile.Subscription.MonthlyPriceUsd,
                    profile.Subscription.MaxSavedExperiments,
                    profile.Subscription.MaxSavedModels,
                    profile.Subscription.StartedAtUtc,
                    profile.Subscription.ExpiresAtUtc,
                    profile.Subscription.IsActive));
}
