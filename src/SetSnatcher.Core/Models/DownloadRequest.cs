namespace SetSnatcher.Core.Models;

public sealed record DownloadRequest(
    TrackItem Track,
    string DestinationFolder,
    string? CookiesPath = null,
    bool EmbedMetadata = true,
    bool KeepOriginal = false,
    bool EmbedArtwork = true,
    bool NormalizeVolume = false);
