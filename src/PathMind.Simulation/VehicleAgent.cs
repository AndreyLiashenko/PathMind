using PathMind.Core.Models;

namespace PathMind.Simulation;

internal sealed class VehicleAgent
{
    private readonly IReadOnlyList<int> _nodePath;
    private readonly IReadOnlyList<Edge> _edgePath;
    private readonly IReadOnlyDictionary<int, Node> _nodesById;
    private int _currentEdgePosition;
    private double _progressOnCurrentEdgeMeters;

    public VehicleAgent(
        int vehicleId,
        int sourceId,
        int targetId,
        IReadOnlyList<int> nodePath,
        IReadOnlyList<Edge> edgePath,
        IReadOnlyDictionary<int, Node> nodesById)
    {
        VehicleId = vehicleId;
        SourceId = sourceId;
        TargetId = targetId;
        _nodePath = nodePath;
        _edgePath = edgePath;
        _nodesById = nodesById;
        IsCompleted = edgePath.Count == 0;
    }

    public int VehicleId { get; }

    public int SourceId { get; }

    public int TargetId { get; }

    public bool IsCompleted { get; private set; }

    public void Advance(double simulatedSeconds)
    {
        if (IsCompleted || simulatedSeconds <= 0d)
        {
            return;
        }

        var distanceMeters = GetCurrentSpeedMetersPerSecond() * simulatedSeconds;
        while (distanceMeters > 0d && !IsCompleted)
        {
            var currentEdge = _edgePath[_currentEdgePosition];
            var remainingMeters = currentEdge.LengthMeters - _progressOnCurrentEdgeMeters;
            if (distanceMeters < remainingMeters)
            {
                _progressOnCurrentEdgeMeters += distanceMeters;
                distanceMeters = 0d;
                continue;
            }

            distanceMeters -= remainingMeters;
            _progressOnCurrentEdgeMeters = 0d;
            _currentEdgePosition++;
            if (_currentEdgePosition >= _edgePath.Count)
            {
                IsCompleted = true;
            }
        }
    }

    public SimulatedVehicleStatus ToStatus()
    {
        if (IsCompleted)
        {
            var completedNode = _nodesById[TargetId];
            return new SimulatedVehicleStatus(
                VehicleId,
                SourceId,
                TargetId,
                TargetId,
                null,
                100d,
                completedNode.Coordinate.Latitude,
                completedNode.Coordinate.Longitude,
                true);
        }

        var currentEdge = _edgePath[_currentEdgePosition];
        var currentNode = _nodesById[_nodePath[_currentEdgePosition]];
        var targetNode = _nodesById[currentEdge.TargetId];
        var progressPercent = currentEdge.LengthMeters <= 0d
            ? 100d
            : Math.Round((_progressOnCurrentEdgeMeters / currentEdge.LengthMeters) * 100d, 2);
        var progressRatio = currentEdge.LengthMeters <= 0d
            ? 1d
            : Math.Clamp(_progressOnCurrentEdgeMeters / currentEdge.LengthMeters, 0d, 1d);
        var latitude = currentNode.Coordinate.Latitude
            + ((targetNode.Coordinate.Latitude - currentNode.Coordinate.Latitude) * progressRatio);
        var longitude = currentNode.Coordinate.Longitude
            + ((targetNode.Coordinate.Longitude - currentNode.Coordinate.Longitude) * progressRatio);

        return new SimulatedVehicleStatus(
            VehicleId,
            SourceId,
            TargetId,
            _nodePath[_currentEdgePosition],
            currentEdge.Id,
            progressPercent,
            Math.Round(latitude, 7),
            Math.Round(longitude, 7),
            false);
    }

    private double GetCurrentSpeedMetersPerSecond() => _edgePath[_currentEdgePosition].SpeedKph / 3.6d;
}
