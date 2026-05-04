using PathMind.Core.Interfaces;
using PathMind.Core.Models;
using PathMind.Core.Models.Messaging;
using PathMind.Graph;
using PathMind.Messaging;
using PathMind.Routing;
using PathMind.Simulation;

namespace PathMind.Simulation.Tests;

public sealed class TrafficSimulationServiceTests
{
    [Fact]
    public async Task Start_ShouldCreateVehiclesAndAdvanceTicks()
    {
        using var context = CreateContext();
        using var service = context.Service;

        var started = service.Start(new SimulationStartOptions(
            VehicleCount: 3,
            TickIntervalMs: 25,
            SpeedMultiplier: 8d,
            RandomSeed: 42));

        await Task.Delay(150);
        var status = service.GetStatus();

        Assert.True(started.IsRunning);
        Assert.True(status.IsRunning);
        Assert.Equal("pathmind-demo", status.GraphName);
        Assert.Equal(3, status.VehicleCount);
        Assert.True(status.TickCount > 0);
        Assert.True(status.ElapsedSimulationSeconds > 0d);
        Assert.All(status.Vehicles, vehicle => Assert.True(vehicle.CurrentNodeId > 0));
    }

    [Fact]
    public async Task Stop_ShouldFreezeSimulationProgress()
    {
        using var context = CreateContext();
        using var service = context.Service;
        service.Start(new SimulationStartOptions(2, 25, 5d, 7));

        await Task.Delay(120);
        var stopped = service.Stop();
        var tickCountAfterStop = stopped.TickCount;

        await Task.Delay(120);
        var statusAfterDelay = service.GetStatus();

        Assert.False(stopped.IsRunning);
        Assert.Equal(tickCountAfterStop, statusAfterDelay.TickCount);
    }

    [Fact]
    public async Task StartAndStop_ShouldPublishSimulationMessages()
    {
        var messageBus = new InMemoryMessageBus();
        using var context = CreateContext(messageBus);
        using var service = context.Service;

        service.Start(new SimulationStartOptions(2, 25, 5d, 7));
        await Task.Delay(120);
        service.Stop();

        var messages = messageBus.GetRecentMessages(limit: 20);

        Assert.Contains(messages, message => message.Topic == MessageTopics.SimulationStarted);
        Assert.Contains(messages, message => message.Topic == MessageTopics.SimulationTick);
        Assert.Contains(messages, message => message.Topic == MessageTopics.SimulationStopped);
    }

    private static SimulationTestContext CreateContext(IMessageBus? messageBus = null)
    {
        var graphsDirectory = CreateIsolatedGraphsDirectory();
        var graphCatalog = new JsonGraphCatalog(graphsDirectory, "pathmind-demo", new JsonRoadGraphLoader());
        var roadGraph = (IRoadGraph)graphCatalog;
        var routingEngine = new RoutingEngine(roadGraph);
        var bus = messageBus ?? new InMemoryMessageBus();

        return new SimulationTestContext(
            new TrafficSimulationService(roadGraph, graphCatalog, routingEngine, bus),
            graphsDirectory);
    }

    private static string CreateIsolatedGraphsDirectory()
    {
        var sourceDirectory = GetGraphsDirectory();
        var targetDirectory = Path.Combine(Path.GetTempPath(), "pathmind-sim-tests", Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(targetDirectory);

        foreach (var filePath in Directory.GetFiles(sourceDirectory))
        {
            var fileName = Path.GetFileName(filePath);
            if (string.Equals(fileName, ".active-graph", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            File.Copy(filePath, Path.Combine(targetDirectory, fileName));
        }

        return targetDirectory;
    }

    private static string GetGraphsDirectory() => Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "graphs"));

    private sealed class SimulationTestContext : IDisposable
    {
        public SimulationTestContext(TrafficSimulationService service, string graphsDirectory)
        {
            Service = service;
            _graphsDirectory = graphsDirectory;
        }

        private readonly string _graphsDirectory;

        public TrafficSimulationService Service { get; }

        public void Dispose()
        {
            Service.Dispose();
            Directory.Delete(_graphsDirectory, recursive: true);
        }
    }
}
