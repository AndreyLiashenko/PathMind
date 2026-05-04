using System.ComponentModel.DataAnnotations;

namespace PathMind.Api.DTOs;

public sealed class RegisterRequestDto
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(120, MinimumLength = 2)]
    public string DisplayName { get; init; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string Password { get; init; } = string.Empty;
}
