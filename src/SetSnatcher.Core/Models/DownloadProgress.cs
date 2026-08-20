namespace SetSnatcher.Core.Models;

public sealed record DownloadProgress(
    TrackState State,
    double? Percentage,
    string? Speed = null,
    string? Eta = null,
    string? Detail = null,
    TrackItem? IdentifiedTrack = null);
