using SetSnatcher.Core.Models;
using SetSnatcher.Infrastructure.Media;

namespace SetSnatcher.Infrastructure.Tests;

public sealed class YtDlpMediaDownloaderTests
{
    [Fact]
    public void DirectSoundCloudUrlsAreNeverRewrittenAsSearches()
    {
        const string url = "https://soundcloud.com/example/sets/my-set";

        Assert.Equal(url, YtDlpMediaAnalyzer.BuildExpression(url, "YouTube Music"));
    }

    [Fact]
    public void ExportifySearchCanRequestYouTubeMusicResults()
    {
        Assert.Equal(
            "ytsearch5:Artist - Track",
            YtDlpMediaAnalyzer.BuildExpression("Artist - Track", "YouTube Music"));
    }

    [Fact]
    public void ExplicitSearchExpressionKeepsRequestedCandidateCount()
    {
        Assert.Equal(
            "ytsearch10:Paper Planes",
            YtDlpMediaAnalyzer.BuildExpression("ytsearch10:Paper Planes", "YouTube Music"));
    }

    [Fact]
    public void PlaylistProbeReadsNameSourceAndTrackCount()
    {
        const string json = """
            {"title":"Night Drive","extractor_key":"SoundcloudSet","playlist_count":12,"entries":[{"id":"1"},{"id":"2"}]}
            """;

        var summary = YtDlpMediaAnalyzer.ParseSummary(json);

        Assert.True(summary.IsCollection);
        Assert.Equal("Night Drive", summary.Title);
        Assert.Equal("SoundCloud", summary.Source);
        Assert.Equal(12, summary.ItemCount);
    }

    [Fact]
    public void FlatSoundCloudEntriesBecomeIndividualDownloadRows()
    {
        const string json = """
            {"title":"Afrito Perron","extractor_key":"SoundcloudSet","playlist_count":2,"entries":[
              {"id":"1","url":"https://soundcloud.com/artist-one/first-track"},
              {"id":"2","url":"https://soundcloud.com/artist-two/second-track"}
            ]}
            """;

        var probe = YtDlpMediaAnalyzer.ParseProbe(json, AudioFormat.Flac);

        Assert.Equal(2, probe.FlatItems.Count);
        Assert.All(probe.FlatItems, track => Assert.Equal("SoundCloud", track.Source));
        Assert.Equal("First Track", probe.FlatItems[0].Title);
        Assert.Equal("Artist One", probe.FlatItems[0].Artist);
        Assert.Equal("https://soundcloud.com/artist-one/first-track", probe.FlatItems[0].WebUrl);
        Assert.Equal(AudioFormat.Flac, probe.FlatItems[0].Format);
    }

    [Fact]
    public void NumericSoundCloudApiEntriesRemainPendingUntilResolved()
    {
        const string json = """
            {"title":"Groovy Techno","extractor_key":"SoundcloudSet","playlist_count":1,"entries":[
              {"id":"1043711287","url":"https://api.soundcloud.com/tracks/1043711287"}
            ]}
            """;

        var track = Assert.Single(YtDlpMediaAnalyzer.ParseProbe(json, AudioFormat.Wav).FlatItems);

        Assert.True(YtDlpMediaAnalyzer.IsUnresolvedSoundCloudReference(track));
        Assert.Equal("Pendiente de identificar", track.Title);
        Assert.Equal(TrackState.Resolving, track.State);
    }

    [Fact]
    public void SoundCloudDrmFailureIsNotReportedAsUnavailable()
    {
        var track = new TrackItem(
            "2169474516",
            "SoundCloud",
            "Pendiente de identificar",
            null,
            null,
            "https://api-v2.soundcloud.com/tracks/2169474516",
            AudioFormat.Wav,
            TrackState.Resolving);

        var result = YtDlpMediaAnalyzer.ClassifySoundCloudFailure(
            track,
            "ERROR: [soundcloud] 2169474516: This video is DRM protected");

        Assert.Equal(SoundCloudResolutionStatus.DrmProtected, result.Status);
        Assert.False(result.IsRetryable);
        Assert.Equal(TrackState.Warning, result.Track.State);
        Assert.Contains("DRM", result.Detail);
    }

    [Fact]
    public void SoundCloudRateLimitRemainsRetryable()
    {
        var track = new TrackItem(
            "2015655587",
            "SoundCloud",
            "Pendiente de identificar",
            null,
            null,
            "https://api-v2.soundcloud.com/tracks/2015655587",
            AudioFormat.Wav,
            TrackState.Resolving);

        var result = YtDlpMediaAnalyzer.ClassifySoundCloudFailure(
            track,
            "WARNING: You have reached the API rate limit. ERROR: HTTP Error 429: Too Many Requests");

        Assert.Equal(SoundCloudResolutionStatus.RateLimited, result.Status);
        Assert.True(result.IsRetryable);
        Assert.Equal(TrackState.Resolving, result.Track.State);
    }

    [Theory]
    [InlineData("https://soundcloud.com/h_al_da_n/sets/afrito-perron", "https://soundcloud.com/h_al_da_n/sets/afrito-perron")]
    [InlineData("https://soundcloud.com/h_al_da_n/sets/afrito-perron/s-cReKr5BaGLG?si=abc&utm_source=clipboard", "https://soundcloud.com/h_al_da_n/sets/afrito-perron/s-cReKr5BaGLG")]
    [InlineData("https://m.soundcloud.com/artist/track?utm_medium=text", "https://soundcloud.com/artist/track")]
    public void SoundCloudUrlsKeepPrivateTokensAndRemoveOnlyTracking(string input, string expected)
    {
        Assert.Equal(expected, SoundCloudUrlNormalizer.NormalizeKnownUrl(input).TrimEnd('/'));
    }

    [Fact]
    public void ArgumentsAreSeparatedAndIncludeRequiredTools()
    {
        var track = new TrackItem("1", "YouTube", "Track", "Artist", null, "https://example.test/watch?v=1", AudioFormat.Wav);
        var request = new DownloadRequest(track, @"C:\Music Folder", EmbedMetadata: true);
        var arguments = YtDlpMediaDownloader.BuildArguments(request, @"C:\Tools\ffmpeg\ffmpeg.exe");

        Assert.Contains(@"C:\Music Folder\%(title)s.%(ext)s", arguments);
        Assert.Contains(@"C:\Tools\ffmpeg", arguments);
        Assert.Contains("--embed-metadata", arguments);
        Assert.Equal(track.WebUrl, arguments[^1]);
    }

    [Fact]
    public void CookiesArePassedAsOneArgumentWithoutLoggingTheirContent()
    {
        var track = new TrackItem("1", "YouTube", "Track", null, null, "https://example.test/1", AudioFormat.Flac);
        var request = new DownloadRequest(track, @"C:\Music", CookiesPath: @"C:\Private Files\cookies.txt");
        var arguments = YtDlpMediaDownloader.BuildArguments(request, @"C:\Tools\ffmpeg.exe");

        var index = arguments.ToList().IndexOf("--cookies");
        Assert.True(index >= 0);
        Assert.Equal(request.CookiesPath, arguments[index + 1]);
    }

    [Fact]
    public void SoundCloudTracksUseCookiesAndRequestPacing()
    {
        var track = new TrackItem("sc-1", "SoundCloud", "Track", null, null, "https://soundcloud.com/example/track", AudioFormat.Wav);
        var request = new DownloadRequest(track, @"C:\Music", CookiesPath: @"C:\Private Files\cookies.txt");

        var arguments = YtDlpMediaDownloader.BuildArguments(request, @"C:\Tools\ffmpeg.exe");

        Assert.Contains("--cookies", arguments);
        Assert.Contains("--sleep-requests", arguments);
        Assert.Contains("--retry-sleep", arguments);
        Assert.Equal(track.WebUrl, arguments[^1]);
    }

    [Fact]
    public void DownloadEmitsMetadataBeforeTransferringTheTrack()
    {
        var track = new TrackItem(
            "1043711287",
            "SoundCloud",
            "Pendiente de identificar",
            null,
            null,
            "https://api.soundcloud.com/tracks/1043711287",
            AudioFormat.Wav,
            TrackState.Resolving,
            CollectionName: "Groovy Techno");

        var arguments = YtDlpMediaDownloader.BuildArguments(
            new DownloadRequest(track, @"C:\Music"),
            @"C:\Tools\ffmpeg.exe");

        Assert.Contains("--no-simulate", arguments);
        var printIndex = arguments.ToList().IndexOf("--print");
        Assert.True(printIndex >= 0);
        Assert.StartsWith("before_dl:setsnatcher-metadata:", arguments[printIndex + 1]);
    }

    [Fact]
    public void MetadataLineUpdatesPendingTrackWithoutLosingPlaylistOrFormat()
    {
        var pending = new TrackItem(
            "1043711287",
            "SoundCloud",
            "Pendiente de identificar",
            null,
            null,
            "https://api.soundcloud.com/tracks/1043711287",
            AudioFormat.Aiff,
            TrackState.Resolving,
            CollectionName: "Groovy Techno");

        var identified = YtDlpMediaDownloader.TryParseIdentifiedTrack(
            "setsnatcher-metadata:1043711287\tArtist Name\tTrack Name\t245.5\thttps://soundcloud.com/artist/track",
            pending);

        Assert.NotNull(identified);
        Assert.Equal("Artist Name", identified.Artist);
        Assert.Equal("Track Name", identified.Title);
        Assert.Equal(TimeSpan.FromSeconds(245.5), identified.Duration);
        Assert.Equal("https://soundcloud.com/artist/track", identified.WebUrl);
        Assert.Equal(AudioFormat.Aiff, identified.Format);
        Assert.Equal("Groovy Techno", identified.CollectionName);
        Assert.Equal(TrackState.Downloading, identified.State);
    }

    [Fact]
    public void DownloaderDoesNotEnableGeoBypass()
    {
        var track = new TrackItem("sc-1", "SoundCloud", "Track", null, null, "https://soundcloud.com/example/track", AudioFormat.Wav);

        var arguments = YtDlpMediaDownloader.BuildArguments(new DownloadRequest(track, @"C:\Music"), @"C:\Tools\ffmpeg.exe");

        Assert.DoesNotContain("--geo-bypass", arguments);
        Assert.DoesNotContain("--xff", arguments);
        Assert.DoesNotContain("--proxy", arguments);
    }

    [Fact]
    public void AiffUsesWavAsAnIntermediateFormat()
    {
        var track = new TrackItem("1", "YouTube", "Track", null, null, "https://example.test/1", AudioFormat.Aiff);
        var arguments = YtDlpMediaDownloader.BuildArguments(new DownloadRequest(track, @"C:\Music"), @"C:\Tools\ffmpeg.exe");
        var formatIndex = arguments.ToList().IndexOf("--audio-format");

        Assert.Equal("wav", arguments[formatIndex + 1]);
    }

    [Fact]
    public void OptionalPostProcessingFlagsAreExplicit()
    {
        var track = new TrackItem("1", "YouTube", "Track", null, null, "https://example.test/1", AudioFormat.Flac);
        var request = new DownloadRequest(
            track,
            @"C:\Music",
            EmbedArtwork: true,
            NormalizeVolume: true);

        var arguments = YtDlpMediaDownloader.BuildArguments(request, @"C:\Tools\ffmpeg.exe");

        Assert.Contains("--embed-thumbnail", arguments);
        var postProcessorIndex = arguments.ToList().IndexOf("--postprocessor-args");
        Assert.True(postProcessorIndex >= 0);
        Assert.Equal("ExtractAudio+ffmpeg:-af loudnorm", arguments[postProcessorIndex + 1]);
    }

    [Theory]
    [InlineData(AudioFormat.Wav)]
    [InlineData(AudioFormat.Aiff)]
    public void PcmFormatsDoNotRequestUnsupportedEmbeddedArtwork(AudioFormat format)
    {
        var track = new TrackItem("1", "SoundCloud", "Track", null, null, "https://soundcloud.com/example/track", format);
        var request = new DownloadRequest(track, @"C:\Music", EmbedArtwork: true);

        var arguments = YtDlpMediaDownloader.BuildArguments(request, @"C:\Tools\ffmpeg.exe");

        Assert.DoesNotContain("--embed-thumbnail", arguments);
        Assert.Contains("--embed-metadata", arguments);
    }

    [Fact]
    public void YouTubeAlternativesUseBundledDenoRuntime()
    {
        var track = new TrackItem(
            "yt-1", "YouTube Music", "Track", "Artist", null,
            "https://youtube.com/watch?v=yt-1", AudioFormat.Wav);

        var arguments = YtDlpMediaDownloader.BuildArguments(
            new DownloadRequest(track, @"C:\Music"),
            @"C:\Tools\ffmpeg.exe",
            @"C:\Tools\deno.exe");

        var runtimeIndex = arguments.ToList().IndexOf("--js-runtimes");
        Assert.True(runtimeIndex >= 0);
        Assert.Equal(@"deno:C:\Tools\deno.exe", arguments[runtimeIndex + 1]);
    }

    [Fact]
    public void YouTubeDownloadsPreferIpv4AndRetryTemporaryMediaFailures()
    {
        var track = new TrackItem(
            "yt-1", "YouTube Music", "Track", "Artist", null,
            "https://youtube.com/watch?v=yt-1", AudioFormat.Wav);

        var arguments = YtDlpMediaDownloader.BuildArguments(
            new DownloadRequest(track, @"C:\Music"),
            @"C:\Tools\ffmpeg.exe",
            @"C:\Tools\deno.exe");

        Assert.Contains("--force-ipv4", arguments);
        Assert.Contains("--retries", arguments);
        Assert.Contains("--fragment-retries", arguments);
        Assert.Contains("--extractor-retries", arguments);
    }

    [Fact]
    public void YouTubeRetryCanUseWebEmbeddedClient()
    {
        var track = new TrackItem(
            "yt-1", "YouTube Music", "Track", "Artist", null,
            "https://youtube.com/watch?v=yt-1", AudioFormat.Wav);

        var arguments = YtDlpMediaDownloader.BuildArguments(
            new DownloadRequest(track, @"C:\Music"),
            @"C:\Tools\ffmpeg.exe",
            @"C:\Tools\deno.exe",
            "web_embedded");

        var extractorIndex = arguments.ToList().IndexOf("--extractor-args");
        Assert.True(extractorIndex >= 0);
        Assert.Equal("youtube:player_client=web_embedded", arguments[extractorIndex + 1]);
    }
}
