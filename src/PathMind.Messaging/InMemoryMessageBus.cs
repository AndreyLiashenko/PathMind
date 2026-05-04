using PathMind.Core.Interfaces;
using PathMind.Core.Models.Messaging;

namespace PathMind.Messaging;

public sealed class InMemoryMessageBus : IMessageBus, IMessageLog
{
    private const int MaxStoredMessages = 256;

    private readonly object _syncRoot = new();
    private readonly List<PublishedMessage> _messages = [];
    private readonly HashSet<string> _topics = new(StringComparer.Ordinal);

    public ValueTask PublishAsync<TMessage>(string topic, TMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var publishedMessage = PublishedMessage.Create(topic, message);

        lock (_syncRoot)
        {
            _topics.Add(topic);
            _messages.Add(publishedMessage);

            if (_messages.Count > MaxStoredMessages)
            {
                _messages.RemoveRange(0, _messages.Count - MaxStoredMessages);
            }
        }

        return ValueTask.CompletedTask;
    }

    public IReadOnlyCollection<string> GetKnownTopics()
    {
        lock (_syncRoot)
        {
            return _topics
                .OrderBy(topic => topic, StringComparer.Ordinal)
                .ToArray();
        }
    }

    public IReadOnlyList<PublishedMessage> GetRecentMessages(string? topic = null, int limit = 50)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        lock (_syncRoot)
        {
            IEnumerable<PublishedMessage> query = _messages;

            if (!string.IsNullOrWhiteSpace(topic))
            {
                query = query.Where(message => string.Equals(message.Topic, topic, StringComparison.Ordinal));
            }

            return query
                .TakeLast(limit)
                .Reverse()
                .ToArray();
        }
    }
}
