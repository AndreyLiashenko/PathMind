using PathMind.Core.Enums;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;
using PathMind.Core.Models.Messaging;

namespace PathMind.Simulation;

public sealed class TrafficSimulationService : ITrafficSimulationService, IDisposable
{
    private readonly IRoadGraph _graph;
    private readonly IGraphCatalog _graphCatalog;
    private readonly IRoutingEngine _routingEngine;
    private readonly IMessageBus _messageBus;
    private Dictionary<int, Edge> _edgeById;
    private readonly Dictionary<int, int> _previousVehicleCountByEdge = [];
    private readonly object _syncRoot = new();
    private readonly List<VehicleAgent> _vehicles = [];
    private CancellationTokenSource? _loopCancellation;
    private Task? _loopTask;
    private string _graphName = string.Empty;
    private int _tickIntervalMs = 100;
    private double _speedMultiplier = 1d;
    private long _tickCount;
    private double _elapsedSimulationSeconds;

    public TrafficSimulationService(
        IRoadGraph graph,
        IGraphCatalog graphCatalog,
        IRoutingEngine routingEngine,
        IMessageBus messageBus)
    {
        _graph = graph;
        _graphCatalog = graphCatalog;
        _routingEngine = routingEngine;
        _messageBus = messageBus;
        _edgeById = _graph.Edges.ToDictionary(edge => edge.Id);
    }

    public SimulationSnapshot Start(SimulationStartOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(options.VehicleCount, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.TickIntervalMs, 20);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.SpeedMultiplier, 0d);

        SimulationSnapshot snapshot;

        lock (_syncRoot)
        {
            if (_loopTask is { IsCompleted: false })
            {
                throw new InvalidOperationException("Simulation is already running.");
            }

            _graphCatalog.RefreshActiveGraph();
            _graphName = _graphCatalog.ActiveGraphName;
            _edgeById = _graph.Edges.ToDictionary(edge => edge.Id);
            _tickIntervalMs = options.TickIntervalMs;
            _speedMultiplier = options.SpeedMultiplier;
            _tickCount = 0;
            _elapsedSimulationSeconds = 0d;
            _vehicles.Clear();
            _previousVehicleCountByEdge.Clear();
            _vehicles.AddRange(CreateVehicles(options));
            var initialVehicleStatuses = _vehicles
                .Select(vehicle => vehicle.ToStatus())
                .OrderBy(vehicle => vehicle.VehicleId)
                .ToArray();
            PublishTrafficUpdates(initialVehicleStatuses);

            _loopCancellation = new CancellationTokenSource();
            _loopTask = RunLoopAsync(_loopCancellation.Token);
            snapshot = CreateSnapshot(initialVehicleStatuses, isRunning: true);
        }

        Publish(MessageTopics.SimulationStarted, ToStartedMessage(snapshot));

        return snapshot;
    }

    public SimulationSnapshot Stop()
    {
        CancellationTokenSource? cancellation;
        Task? loopTask;
        var wasRunning = false;

        lock (_syncRoot)
        {
            wasRunning = _loopTask is { IsCompleted: false };
            cancellation = _loopCancellation;
            loopTask = _loopTask;
            _loopCancellation = null;
            _loopTask = null;
        }

        if (cancellation is not null)
        {
            cancellation.Cancel();
            try
            {
                loopTask?.Wait(TimeSpan.FromSeconds(5));
            }
            catch (AggregateException exception) when (exception.InnerExceptions.All(inner => inner is OperationCanceledException))
            {
            }
            finally
            {
                cancellation.Dispose();
            }
        }

        SimulationSnapshot snapshot;

        lock (_syncRoot)
        {
            _previousVehicleCountByEdge.Clear();
            var vehicleStatuses = _vehicles
                .Select(vehicle => vehicle.ToStatus())
                .OrderBy(vehicle => vehicle.VehicleId)
                .ToArray();
            snapshot = CreateSnapshot(vehicleStatuses, isRunning: false);
        }

        if (wasRunning)
        {
            Publish(MessageTopics.SimulationStopped, ToStoppedMessage(snapshot));
        }

        return snapshot;
    }

    public SimulationSnapshot GetStatus()
    {
        lock (_syncRoot)
        {
            var vehicleStatuses = _vehicles
                .Select(vehicle => vehicle.ToStatus())
                .OrderBy(vehicle => vehicle.VehicleId)
                .ToArray();
            return CreateSnapshot(vehicleStatuses, isRunning: _loopTask is { IsCompleted: false });
        }
    }

    public void Dispose()
    {
        Stop();
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(_tickIntervalMs));

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            SimulationSnapshot snapshot;

            lock (_syncRoot)
            {
                var simulatedSecondsPerTick = (_tickIntervalMs / 1000d) * _speedMultiplier;
                foreach (var vehicle in _vehicles)
                {
                    vehicle.Advance(simulatedSecondsPerTick);
                }

                _tickCount++;
                _elapsedSimulationSeconds += simulatedSecondsPerTick;
                var vehicleStatuses = _vehicles
                    .Select(vehicle => vehicle.ToStatus())
                    .OrderBy(vehicle => vehicle.VehicleId)
                    .ToArray();
                PublishTrafficUpdates(vehicleStatuses);
                snapshot = CreateSnapshot(vehicleStatuses, isRunning: true);
            }

            await _messageBus.PublishAsync(
                MessageTopics.SimulationTick,
                ToTickMessage(snapshot),
                cancellationToken);
        }
    }

    private IEnumerable<VehicleAgent> CreateVehicles(SimulationStartOptions options)
    {
        var random = new Random(options.RandomSeed);
        var nodeIds = _graph.Nodes.Select(node => node.Id).ToArray();
        var nodesById = _graph.Nodes.ToDictionary(node => node.Id);
        if (nodeIds.Length < 2)
        {
            throw new InvalidOperationException("Simulation requires a graph with at least two nodes.");
        }

        var generatedVehicles = 0;
        var attempts = 0;
        var maxAttempts = Math.Max(options.VehicleCount * 30, nodeIds.Length * 4);
        var successfulRoutes = new List<RouteSearchResult>();
        while (generatedVehicles < options.VehicleCount && attempts < maxAttempts)
        {
            attempts++;
            var sourceId = nodeIds[random.Next(nodeIds.Length)];
            var targetId = nodeIds[random.Next(nodeIds.Length)];
            if (sourceId == targetId)
            {
                continue;
            }

            RouteSearchResult route;
            try
            {
                route = _routingEngine.FindRoute(
                    sourceId,
                    targetId,
                    RoutingMethod.Dijkstra,
                    HeuristicType.None);
            }
            catch (InvalidOperationException)
            {
                continue;
            }

            successfulRoutes.Add(route);
            var routeEdges = route.Route.EdgePath
                .Select(_graph.GetEdgeByIndex)
                .ToArray();

            generatedVehicles++;
            yield return new VehicleAgent(
                generatedVehicles,
                route.Route.NodePath[0],
                route.Route.NodePath[^1],
                route.Route.NodePath,
                routeEdges,
                nodesById);
        }

        if (generatedVehicles == 0)
        {
            throw new InvalidOperationException("Simulation requires at least one reachable source/target pair.");
        }

        while (generatedVehicles < options.VehicleCount)
        {
            var fallbackRoute = successfulRoutes[random.Next(successfulRoutes.Count)];
            var routeEdges = fallbackRoute.Route.EdgePath
                .Select(_graph.GetEdgeByIndex)
                .ToArray();

            generatedVehicles++;
            yield return new VehicleAgent(
                generatedVehicles,
                fallbackRoute.Route.NodePath[0],
                fallbackRoute.Route.NodePath[^1],
                fallbackRoute.Route.NodePath,
                routeEdges,
                nodesById);
        }
    }

    private SimulationSnapshot CreateSnapshot(IReadOnlyList<SimulatedVehicleStatus> vehicleStatuses, bool isRunning)
    {
        return new SimulationSnapshot(
            isRunning,
            _graphName,
            vehicleStatuses.Count,
            vehicleStatuses.Count(vehicle => vehicle.IsCompleted),
            _tickCount,
            Math.Round(_elapsedSimulationSeconds, 2),
            _tickIntervalMs,
            _speedMultiplier,
            vehicleStatuses);
    }

    private void PublishTrafficUpdates(IReadOnlyList<SimulatedVehicleStatus> vehicleStatuses)
    {
        var currentVehicleCountByEdge = vehicleStatuses
            .Where(vehicle => vehicle.CurrentEdgeId is not null)
            .GroupBy(vehicle => vehicle.CurrentEdgeId!.Value)
            .ToDictionary(group => group.Key, group => group.Count());

        var relevantEdgeIds = currentVehicleCountByEdge.Keys
            .Concat(_previousVehicleCountByEdge.Keys)
            .Distinct()
            .ToArray();
        if (relevantEdgeIds.Length == 0)
        {
            return;
        }

        var observations = new List<TrafficEdgeObservation>(relevantEdgeIds.Length);
        foreach (var edgeId in relevantEdgeIds)
        {
            if (!_edgeById.TryGetValue(edgeId, out var edge))
            {
                continue;
            }

            var currentCount = currentVehicleCountByEdge.GetValueOrDefault(edgeId);
            var previousCount = _previousVehicleCountByEdge.GetValueOrDefault(edgeId);
            var estimatedCapacity = EstimateEdgeCapacity(edge);
            var loadFactor = Math.Clamp(currentCount / estimatedCapacity, 0d, 1d);
            var trafficTrend = Math.Clamp((currentCount - previousCount) / estimatedCapacity, -1d, 1d);
            var speedEfficiency = Math.Clamp(1d - (0.68d * loadFactor) - (0.14d * Math.Max(trafficTrend, 0d)), 0.18d, 1d);
            var observedSpeedKph = Math.Max(edge.SpeedKph * speedEfficiency, 1d);

            observations.Add(new TrafficEdgeObservation(
                edgeId,
                Math.Round(observedSpeedKph, 3),
                new FuzzyFeatureVector(
                    Math.Round(speedEfficiency, 4),
                    Math.Round(loadFactor, 4),
                    Math.Round(trafficTrend, 4))));
        }

        if (observations.Count > 0)
        {
            Publish(
                MessageTopics.TrafficUpdates,
                new TrafficObservationBatchMessage(
                    _graphName,
                    _tickCount,
                    Math.Round(_elapsedSimulationSeconds, 2),
                    observations,
                    DateTimeOffset.UtcNow));
        }

        _previousVehicleCountByEdge.Clear();
        foreach (var pair in currentVehicleCountByEdge)
        {
            _previousVehicleCountByEdge[pair.Key] = pair.Value;
        }
    }

    private static double EstimateEdgeCapacity(Edge edge)
    {
        var laneEquivalent = edge.RoadClass switch
        {
            "motorway" => 6d,
            "trunk" => 5d,
            "primary" => 4d,
            "secondary" => 3d,
            _ => 2d
        };

        return Math.Max(1d, Math.Round((edge.LengthMeters / 35d) * laneEquivalent, 2));
    }

    private void Publish<TMessage>(string topic, TMessage message)
    {
        _messageBus.PublishAsync(topic, message).GetAwaiter().GetResult();
    }

    private static SimulationStartedMessage ToStartedMessage(SimulationSnapshot snapshot) =>
        new(
            snapshot.GraphName,
            snapshot.VehicleCount,
            snapshot.TickIntervalMs,
            snapshot.SpeedMultiplier,
            snapshot.TickCount,
            snapshot.ElapsedSimulationSeconds,
            DateTimeOffset.UtcNow);

    private static SimulationTickMessage ToTickMessage(SimulationSnapshot snapshot) =>
        new(
            snapshot.GraphName,
            snapshot.VehicleCount,
            snapshot.CompletedVehicleCount,
            snapshot.TickCount,
            snapshot.ElapsedSimulationSeconds,
            DateTimeOffset.UtcNow);

    private static SimulationStoppedMessage ToStoppedMessage(SimulationSnapshot snapshot) =>
        new(
            snapshot.GraphName,
            snapshot.VehicleCount,
            snapshot.CompletedVehicleCount,
            snapshot.TickCount,
            snapshot.ElapsedSimulationSeconds,
            DateTimeOffset.UtcNow);
}
