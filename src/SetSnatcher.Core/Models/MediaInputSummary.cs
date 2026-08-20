namespace SetSnatcher.Core.Models;

public sealed record MediaInputSummary(
    string Title,
    string Source,
    int ItemCount,
    bool IsCollection);

public sealed record MediaInputProbe(
    MediaInputSummary Summary,
    IReadOnlyList<TrackItem> FlatItems);

public sealed record TrackResolutionProgress(
    int ResolvedCount,
    int TotalCount,
    TrackItem Track);

public enum SoundCloudResolutionStatus
{
    Resolved,
    DrmProtected,
    RateLimited,
    RegionRestricted,
    Failed
}

public sealed record SoundCloudTrackResolution(
    TrackItem Track,
    SoundCloudResolutionStatus Status,
    string? Detail = null)
{
    public bool IsRetryable => Status is SoundCloudResolutionStatus.RateLimited or SoundCloudResolutionStatus.Failed;
}
