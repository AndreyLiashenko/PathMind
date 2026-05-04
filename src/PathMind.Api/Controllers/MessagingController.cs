using Microsoft.AspNetCore.Mvc;
using PathMind.Api.DTOs;
using PathMind.Core.Interfaces;
using PathMind.Core.Models.Messaging;

namespace PathMind.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class MessagingController : ControllerBase
{
    private readonly IMessageLog _messageLog;

    public MessagingController(IMessageLog messageLog)
    {
        _messageLog = messageLog;
    }

    [HttpGet("topics")]
    public ActionResult<IReadOnlyList<MessageTopicDto>> GetTopics()
    {
        var knownTopics = new HashSet<string>(_messageLog.GetKnownTopics(), StringComparer.Ordinal);
        foreach (var topic in MessageTopics.All)
        {
            knownTopics.Add(topic);
        }

        var topics = knownTopics
            .OrderBy(topic => topic, StringComparer.Ordinal)
            .Select(topic => new MessageTopicDto(
                topic,
                _messageLog.GetRecentMessages(topic, 256).Count))
            .ToArray();

        return Ok(topics);
    }

    [HttpGet("messages")]
    public ActionResult<IReadOnlyList<PublishedMessageDto>> GetMessages([FromQuery] string? topic, [FromQuery] int limit = 50)
    {
        try
        {
            var messages = _messageLog.GetRecentMessages(topic, limit)
                .Select(message => new PublishedMessageDto(
                    message.Topic,
                    message.MessageType,
                    message.PublishedAtUtc,
                    message.Payload.Clone()))
                .ToArray();

            return Ok(messages);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The message query is invalid.",
                Detail = exception.Message
            });
        }
    }
}
