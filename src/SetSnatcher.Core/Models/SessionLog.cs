namespace SetSnatcher.Core.Models;

public sealed record SessionLog(
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    SessionState State,
    AudioFormat Format,
    IReadOnlyList<SessionLogEntry> Tracks);

public sealed record SessionLogEntry(
    string TrackId,
    string Title,
    string? Artist,
    string State,
    string? Detail);
