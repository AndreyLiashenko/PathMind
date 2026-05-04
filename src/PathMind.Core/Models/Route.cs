namespace PathMind.Core.Models;

public sealed record Route(
    IReadOnlyList<int> NodePath,
    IReadOnlyList<int> EdgePath,
    double TotalDistanceMeters,
    double TotalEtaSeconds);
