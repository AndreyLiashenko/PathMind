using PathMind.Core.Interfaces;
using PathMind.Core.Models;
using PathMind.Core.Models.Messaging;
using PathMind.DatasetGenerator;
using PathMind.Graph;
using PathMind.Routing;
using PathMind.Simulation;

DatasetGeneratorOptions options;
try
{
    options = DatasetGeneratorOptions.Parse(args);
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine();
    Console.Error.WriteLine(DatasetGeneratorOptions.GetUsage());
    return 1;
}

if (options.ShowHelp)
{
    Console.WriteLine(DatasetGeneratorOptions.GetUsage());
    return 0;
}

var loader = new JsonRoadGraphLoader();
var graphCatalog = new StaticGraphCatalog(options.GraphsPath, loader, options.GraphName);
var graph = (IRoadGraph)graphCatalog;
var routingEngine = new RoutingEngine(graph);
using var messageBus = new RecordingMessageBus();
using var simulationService = new TrafficSimulationService(graph, graphCatalog, routingEngine, messageBus);
var nodeSpeedState = NodeSpeedState.Create(graph);
using var writer = new DatasetWriter(options.OutputPath, graphCatalog.ActiveGraphName, graph, nodeSpeedState.BaseSpeedByNodeId);

Console.WriteLine($"Writing dataset to {options.OutputPath}");
Console.WriteLine($"Using graph `{graphCatalog.ActiveGraphName}` with {graph.Nodes.Count} nodes and {graph.Edges.Count} edges.");

var random = new Random(options.MasterSeed);
for (var scenarioIndex = 1; scenarioIndex <= options.ScenarioCount; scenarioIndex++)
{
    var scenario = options.CreateScenario(random, scenarioIndex);
    nodeSpeedState.Reset();
    messageBus.Drain();

    Console.WriteLine(
        $"[{scenarioIndex}/{options.ScenarioCount}] {scenario.ScenarioId}: vehicles={scenario.VehicleCount}, seed={scenario.RandomSeed}, speedMultiplier={scenario.SpeedMultiplier:0.##}");

    simulationService.Start(new SimulationStartOptions(
        scenario.VehicleCount,
        scenario.TickIntervalMs,
        scenario.SpeedMultiplier,
        scenario.RandomSeed));

    var wroteInitialNodeMatrixRow = false;
    SimulationSnapshot? finalSnapshot = null;

    while (finalSnapshot is null)
    {
        var capturedMessage = await messageBus.ReadAsync();
        switch (capturedMessage.Message)
        {
            case TrafficObservationBatchMessage batch when IsActiveGraphMessage(batch.GraphName, graphCatalog.ActiveGraphName):
            {
                nodeSpeedState.Apply(batch.Observations);
                writer.WriteEdgeObservations(
                    scenario,
                    scenario.StartTimestampUtc.AddSeconds(batch.ElapsedSimulationSeconds),
                    batch.Observations,
                    batch.TickCount,
                    batch.ElapsedSimulationSeconds);

                if (batch.TickCount == 0 && !wroteInitialNodeMatrixRow)
                {
                    writer.WriteNodeSpeedRow(
                        scenario,
                        batch.TickCount,
                        batch.ElapsedSimulationSeconds,
                        scenario.StartTimestampUtc.AddSeconds(batch.ElapsedSimulationSeconds),
                        nodeSpeedState);
                    wroteInitialNodeMatrixRow = true;
                }

                break;
            }
            case SimulationTickMessage tick when IsActiveGraphMessage(tick.GraphName, graphCatalog.ActiveGraphName):
            {
                writer.WriteNodeSpeedRow(
                    scenario,
                    tick.TickCount,
                    tick.ElapsedSimulationSeconds,
                    scenario.StartTimestampUtc.AddSeconds(tick.ElapsedSimulationSeconds),
                    nodeSpeedState);

                if (ReachedScenarioLimit(scenario, tick))
                {
                    finalSnapshot = simulationService.Stop();
                }

                break;
            }
        }
    }

    writer.WriteScenarioSummary(scenario, finalSnapshot);
}

Console.WriteLine("Dataset generation completed.");
return 0;

static bool IsActiveGraphMessage(string graphName, string activeGraphName) =>
    string.Equals(graphName, activeGraphName, StringComparison.OrdinalIgnoreCase);

static bool ReachedScenarioLimit(ScenarioDefinition scenario, SimulationTickMessage tick)
{
    var reachedTickLimit = scenario.MaxTicks.HasValue && tick.TickCount >= scenario.MaxTicks.Value;
    var reachedTimeLimit = scenario.MaxSimulationSeconds > 0d && tick.ElapsedSimulationSeconds >= scenario.MaxSimulationSeconds;
    return reachedTickLimit || reachedTimeLimit;
}

internal sealed record ScenarioDefinition(
    string ScenarioId,
    int ScenarioIndex,
    int VehicleCount,
    int TickIntervalMs,
    double SpeedMultiplier,
    int RandomSeed,
    double MaxSimulationSeconds,
    long? MaxTicks,
    DateTimeOffset StartTimestampUtc);

internal sealed record CapturedBusMessage(string Topic, object Message);

internal sealed class RecordingMessageBus : IMessageBus, IDisposable
{
    private readonly System.Threading.Channels.Channel<CapturedBusMessage> _channel =
        System.Threading.Channels.Channel.CreateUnbounded<CapturedBusMessage>(
            new System.Threading.Channels.UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

    public ValueTask PublishAsync<TMessage>(string topic, TMessage message, CancellationToken cancellationToken = default)
    {
        _channel.Writer.TryWrite(new CapturedBusMessage(topic, message!));
        return ValueTask.CompletedTask;
    }

    public async ValueTask<CapturedBusMessage> ReadAsync(CancellationToken cancellationToken = default) =>
        await _channel.Reader.ReadAsync(cancellationToken);

    public void Drain()
    {
        while (_channel.Reader.TryRead(out _))
        {
        }
    }

    public void Dispose()
    {
        _channel.Writer.TryComplete();
    }
}

internal sealed class StaticGraphCatalog : IRoadGraph, IGraphCatalog
{
    private readonly IReadOnlyDictionary<string, JsonRoadGraphLoader.LoadedGraphAsset> _assetsByName;
    private JsonRoadGraphLoader.LoadedGraphAsset _activeAsset;

    public StaticGraphCatalog(string graphsRootPath, JsonRoadGraphLoader loader, string? requestedGraphName)
    {
        if (!Directory.Exists(graphsRootPath))
        {
            throw new DirectoryNotFoundException($"Graph directory '{graphsRootPath}' was not found.");
        }

        var assets = Directory.EnumerateFiles(graphsRootPath, "*.json", SearchOption.TopDirectoryOnly)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(filePath => loader.Load(filePath))
            .ToArray();

        if (assets.Length == 0)
        {
            throw new InvalidOperationException($"Graph directory '{graphsRootPath}' does not contain any '*.json' graphs.");
        }

        _assetsByName = assets.ToDictionary(asset => asset.Metadata.Name, StringComparer.OrdinalIgnoreCase);
        var initialGraphName = !string.IsNullOrWhiteSpace(requestedGraphName)
            ? requestedGraphName
            : assets[0].Metadata.Name;
        _activeAsset = ResolveAsset(initialGraphName);
    }

    public string ActiveGraphName => _activeAsset.Metadata.Name;

    public IReadOnlyList<Node> Nodes => _activeAsset.Graph.Nodes;

    public IReadOnlyList<Edge> Edges => _activeAsset.Graph.Edges;

    public IReadOnlyList<AvailableGraph> GetAvailableGraphs() =>
        _assetsByName.Values
            .Select(asset => asset.Metadata with
            {
                IsActive = string.Equals(asset.Metadata.Name, ActiveGraphName, StringComparison.OrdinalIgnoreCase)
            })
            .OrderBy(graph => graph.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public void RefreshActiveGraph()
    {
    }

    public AvailableGraph LoadGraph(string graphName)
    {
        _activeAsset = ResolveAsset(graphName);
        return _activeAsset.Metadata with { IsActive = true };
    }

    public bool ContainsNode(int nodeId) => _activeAsset.Graph.ContainsNode(nodeId);

    public Node GetNode(int nodeId) => _activeAsset.Graph.GetNode(nodeId);

    public Edge GetEdgeByIndex(int edgeIndex) => _activeAsset.Graph.GetEdgeByIndex(edgeIndex);

    public IReadOnlyList<int> GetOutgoingEdgeIndices(int nodeId) => _activeAsset.Graph.GetOutgoingEdgeIndices(nodeId);

    public GraphStats GetStats() => _activeAsset.Graph.GetStats();

    private JsonRoadGraphLoader.LoadedGraphAsset ResolveAsset(string graphName) =>
        _assetsByName.TryGetValue(graphName, out var asset)
            ? asset
            : throw new KeyNotFoundException($"Graph '{graphName}' was not found.");
}
