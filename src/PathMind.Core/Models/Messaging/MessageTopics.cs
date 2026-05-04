namespace PathMind.Core.Models.Messaging;

public static class MessageTopics
{
    public const string GraphLoaded = "pathmind.graph.loaded";
    public const string RoutingRequested = "pathmind.routing.requested";
    public const string RoutingCompleted = "pathmind.routing.completed";
    public const string RoutingCompared = "pathmind.routing.compared";
    public const string TrafficUpdates = "traffic_updates";
    public const string FuzzyRules = "fuzzy-rules";
    public const string SimulationStarted = "pathmind.simulation.started";
    public const string SimulationTick = "pathmind.simulation.tick";
    public const string SimulationStopped = "pathmind.simulation.stopped";

    public static IReadOnlyList<string> All { get; } =
    [
        GraphLoaded,
        RoutingRequested,
        RoutingCompleted,
        RoutingCompared,
        TrafficUpdates,
        FuzzyRules,
        SimulationStarted,
        SimulationTick,
        SimulationStopped
    ];
}
