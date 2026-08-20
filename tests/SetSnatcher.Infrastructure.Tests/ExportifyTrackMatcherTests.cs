using SetSnatcher.Core.Models;
using SetSnatcher.Infrastructure.Csv;

namespace SetSnatcher.Infrastructure.Tests;

public sealed class ExportifyTrackMatcherTests
{
    [Fact]
    public void PrefersMatchingTitleArtistAndDuration()
    {
        var source = new CsvImportRow(
            2,
            "Fred again..",
            "Delilah (pull me out of this)",
            null,
            true,
            "Lista",
            Duration: TimeSpan.FromSeconds(250),
            IsExportify: true);
        var wrong = new TrackItem("wrong", "YouTube", "Delilah live cover", "Other Artist", TimeSpan.FromSeconds(340), "https://youtube.test/wrong", AudioFormat.Wav);
        var correct = new TrackItem("correct", "YouTube", "Fred again.. - Delilah (pull me out of this)", "Fred again..", TimeSpan.FromSeconds(249), "https://youtube.test/correct", AudioFormat.Wav);

        var match = ExportifyTrackMatcher.FindBest(source, [wrong, correct]);

        Assert.NotNull(match);
        Assert.Equal("correct", match.Track.Id);
        Assert.False(match.RequiresReview);
    }

    [Fact]
    public void SoundCloudFallbackAcceptsAdditionalArtistCreditsWhenCoreMetadataMatches()
    {
        var source = new TrackItem(
            "sc-1", "SoundCloud", "Así", "Dazed", TimeSpan.FromSeconds(170.7),
            "https://soundcloud.com/dazedmusica/asi", AudioFormat.Wav);
        var candidate = new TrackItem(
            "yt-1", "YouTube", "Dazed, Ramon Bedoya - Así [SORNE]", "SORNE", TimeSpan.FromSeconds(171),
            "https://youtube.com/watch?v=yt-1", AudioFormat.Wav);

        var match = ExportifyTrackMatcher.FindBestSoundCloudFallback(source, [candidate]);

        Assert.NotNull(match);
        Assert.False(match.RequiresReview);
        Assert.True(match.Confidence >= ExportifyTrackMatcher.SoundCloudFallbackThreshold);
    }

    [Fact]
    public void SoundCloudFallbackRejectsCandidateWithOnlyMatchingDuration()
    {
        var source = new TrackItem(
            "sc-1", "SoundCloud", "Así", "Dazed", TimeSpan.FromSeconds(170),
            "https://soundcloud.com/dazedmusica/asi", AudioFormat.Wav);
        var candidate = new TrackItem(
            "yt-1", "YouTube", "Completely Different Song", "Another Artist", TimeSpan.FromSeconds(170),
            "https://youtube.com/watch?v=yt-1", AudioFormat.Wav);

        var match = ExportifyTrackMatcher.FindBestSoundCloudFallback(source, [candidate]);

        Assert.NotNull(match);
        Assert.True(match.RequiresReview);
    }

    [Fact]
    public void SoundCloudFallbackAcceptsExactTitleAndDurationWhenUploaderIsALabel()
    {
        var source = new TrackItem(
            "sc-1", "SoundCloud", "Imposition", "HEKATE Records", TimeSpan.FromSeconds(336.4),
            "https://soundcloud.com/hekaterecords/imposition", AudioFormat.Wav);
        var candidate = new TrackItem(
            "yt-1", "YouTube", "VENTUR - Imposition (HEK013)", "VENTUR - Topic", TimeSpan.FromSeconds(337),
            "https://youtube.com/watch?v=yt-1", AudioFormat.Wav);

        var match = ExportifyTrackMatcher.FindBestSoundCloudFallback(source, [candidate]);

        Assert.NotNull(match);
        Assert.False(match.RequiresReview);
        Assert.True(match.Confidence >= ExportifyTrackMatcher.SoundCloudFallbackThreshold);
    }

    [Fact]
    public void MarksWeakResultForReview()
    {
        var source = new CsvImportRow(2, "Artist A", "Original Track", null, true, "Lista", IsExportify: true);
        var unrelated = new TrackItem("x", "YouTube", "Completely Different", "Artist B", null, "https://youtube.test/x", AudioFormat.Wav);

        var match = ExportifyTrackMatcher.FindBest(source, [unrelated]);

        Assert.NotNull(match);
        Assert.True(match.RequiresReview);
    }
}
