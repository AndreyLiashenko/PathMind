using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PathMind.Api.DTOs;
using PathMind.Persistence;

namespace PathMind.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class SubscriptionsController : ControllerBase
{
    private readonly ISubscriptionService _subscriptionService;

    public SubscriptionsController(ISubscriptionService subscriptionService)
    {
        _subscriptionService = subscriptionService;
    }

    [HttpGet("plans")]
    public async Task<ActionResult<IReadOnlyList<SubscriptionPlanDto>>> GetPlans(CancellationToken cancellationToken)
    {
        var plans = await _subscriptionService.GetPlansAsync(cancellationToken);
        return Ok(plans.Select(plan => new SubscriptionPlanDto(
            plan.Code,
            plan.DisplayName,
            plan.MonthlyPriceUsd,
            plan.MaxSavedExperiments,
            plan.MaxSavedModels,
            plan.IsDefault)).ToArray());
    }

    [Authorize]
    [HttpGet("current")]
    public async Task<ActionResult<UserSubscriptionDto>> GetCurrent(CancellationToken cancellationToken)
    {
        var subscription = await _subscriptionService.GetCurrentSubscriptionAsync(GetUserId(), cancellationToken);
        return subscription is null ? NotFound() : Ok(ToDto(subscription));
    }

    [Authorize]
    [HttpPost("activate")]
    public async Task<ActionResult<UserSubscriptionDto>> Activate([FromBody] ActivateSubscriptionRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var subscription = await _subscriptionService.ActivatePlanAsync(GetUserId(), request.PlanCode, cancellationToken);
            return Ok(ToDto(subscription));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Subscription activation failed.",
                Detail = exception.Message
            });
        }
    }

    private Guid GetUserId()
    {
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(rawUserId, out var userId)
            ? userId
            : throw new InvalidOperationException("The current JWT token does not contain a valid user id.");
    }

    private static UserSubscriptionDto ToDto(UserSubscriptionInfo subscription) =>
        new(
            subscription.PlanCode,
            subscription.PlanDisplayName,
            subscription.MonthlyPriceUsd,
            subscription.MaxSavedExperiments,
            subscription.MaxSavedModels,
            subscription.StartedAtUtc,
            subscription.ExpiresAtUtc,
            subscription.IsActive);
}
