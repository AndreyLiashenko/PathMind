using System.ComponentModel.DataAnnotations;

namespace PathMind.Api.DTOs;

public sealed class ApplyAdaptiveTrafficRequestDto
{
    [Required]
    [MinLength(1)]
    public IReadOnlyList<TrafficEdgeObservationDto> Observations { get; init; } = [];
}
