using System.ComponentModel.DataAnnotations;

namespace PathMind.Api.DTOs;

public sealed class RefreshTokenRequestDto
{
    [Required]
    public string RefreshToken { get; init; } = string.Empty;
}
