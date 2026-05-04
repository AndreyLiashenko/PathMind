namespace PathMind.Core.Interfaces;

public interface IMessageBus
{
    ValueTask PublishAsync<TMessage>(string topic, TMessage message, CancellationToken cancellationToken = default);
}
