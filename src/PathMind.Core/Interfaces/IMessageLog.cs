using PathMind.Core.Models.Messaging;

namespace PathMind.Core.Interfaces;

public interface IMessageLog
{
    IReadOnlyCollection<string> GetKnownTopics();

    IReadOnlyList<PublishedMessage> GetRecentMessages(string? topic = null, int limit = 50);
}
