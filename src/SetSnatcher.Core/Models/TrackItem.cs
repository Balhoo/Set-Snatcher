namespace SetSnatcher.Core.Models;

public sealed record TrackItem(
    string Id,
    string Source,
    string Title,
    string? Artist,
    TimeSpan? Duration,
    string? WebUrl,
    AudioFormat Format,
    TrackState State = TrackState.Queued,
    double? Progress = null,
    string? StatusDetail = null,
    string? CollectionName = null);
