using System.ComponentModel.DataAnnotations;

namespace PathMind.Api.DTOs;

public sealed class ActivateSubscriptionRequestDto
{
    [Required]
    public string PlanCode { get; init; } = string.Empty;
}
