using PathMind.Core.Enums;
using PathMind.Core.Models.Messaging;

namespace PathMind.Messaging.Tests;

public sealed class InMemoryMessageBusTests
{
    [Fact]
    public async Task PublishAsync_ShouldStoreMessagesAndTrackTopics()
    {
        var bus = new InMemoryMessageBus();

        await bus.PublishAsync(
            MessageTopics.RoutingRequested,
            new RoutingRequestedMessage(1, 6, RoutingMethod.AStar, HeuristicType.Euclidean, RouteCostMode.Base, "pathmind-demo", DateTimeOffset.UtcNow));
        await bus.PublishAsync(
            MessageTopics.SimulationStarted,
            new SimulationStartedMessage("pathmind-demo", 3, 100, 2d, 0, 0d, DateTimeOffset.UtcNow));

        var topics = bus.GetKnownTopics();
        var messages = bus.GetRecentMessages(limit: 10);

        Assert.Equal(new[] { MessageTopics.RoutingRequested, MessageTopics.SimulationStarted }, topics);
        Assert.Equal(2, messages.Count);
        Assert.Equal(MessageTopics.SimulationStarted, messages[0].Topic);
        Assert.Equal(nameof(SimulationStartedMessage), messages[0].MessageType);
    }

    [Fact]
    public async Task GetRecentMessages_ShouldFilterByTopicAndReturnNewestFirst()
    {
        var bus = new InMemoryMessageBus();

        await bus.PublishAsync(
            MessageTopics.SimulationTick,
            new SimulationTickMessage("pathmind-demo", 4, 1, 1, 0.5d, DateTimeOffset.UtcNow.AddSeconds(-2)));
        await bus.PublishAsync(
            MessageTopics.RoutingCompleted,
            new RouteCalculatedMessage(1, 6, RoutingMethod.Dijkstra, HeuristicType.None, RouteCostMode.Base, "pathmind-demo", [1, 2, 4, 6], 2900d, 201.6d, 4, 0.6d, DateTimeOffset.UtcNow.AddSeconds(-1)));
        await bus.PublishAsync(
            MessageTopics.SimulationTick,
            new SimulationTickMessage("pathmind-demo", 4, 2, 2, 1.0d, DateTimeOffset.UtcNow));

        var messages = bus.GetRecentMessages(MessageTopics.SimulationTick, 5);

        Assert.Equal(2, messages.Count);
        Assert.All(messages, message => Assert.Equal(MessageTopics.SimulationTick, message.Topic));
        Assert.True(messages[0].PublishedAtUtc >= messages[1].PublishedAtUtc);
    }
}
