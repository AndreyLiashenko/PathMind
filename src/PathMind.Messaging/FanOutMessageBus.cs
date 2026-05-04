using PathMind.Core.Interfaces;

namespace PathMind.Messaging;

public sealed class FanOutMessageBus : IMessageBus
{
    private readonly IReadOnlyList<IMessageBus> _buses;

    public FanOutMessageBus(params IMessageBus[] buses)
    {
        _buses = buses;
    }

    public async ValueTask PublishAsync<TMessage>(string topic, TMessage message, CancellationToken cancellationToken = default)
    {
        foreach (var bus in _buses)
        {
            await bus.PublishAsync(topic, message, cancellationToken);
        }
    }
}
