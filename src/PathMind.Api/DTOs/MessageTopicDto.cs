namespace PathMind.Api.DTOs;

public sealed record MessageTopicDto(
    string Name,
    int RecentMessageCount);
