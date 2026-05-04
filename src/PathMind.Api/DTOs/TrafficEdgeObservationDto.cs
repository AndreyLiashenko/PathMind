using System.ComponentModel.DataAnnotations;

namespace PathMind.Api.DTOs;

public sealed class TrafficEdgeObservationDto
{
    [Range(1, int.MaxValue)]
    public int EdgeId { get; init; }

    [Range(0.01d, double.MaxValue)]
    public double SpeedKph { get; init; }

    public double SpeedEfficiency { get; init; }

    public double LoadFactor { get; init; }

    public double TrafficTrend { get; init; }
}
