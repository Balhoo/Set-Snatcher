using SetSnatcher.Infrastructure.Csv;

namespace SetSnatcher.Infrastructure.Tests;

public sealed class CsvImportParserTests
{
    [Fact]
    public async Task ParsesExportifyAliasesAndQuotedCommas()
    {
        var path = Path.Combine(Path.GetTempPath(), $"set-snatcher-{Guid.NewGuid():N}.csv");
        await File.WriteAllTextAsync(path, "Track Name,Artist,URL\n\"Track, Extended\",Artist A,https://example.test/1\nTrack B,Artist B,\n");

        try
        {
            var result = await new CsvImportParser().ParseAsync(path);
            Assert.Equal(2, result.ValidCount);
            Assert.Equal("Track, Extended", result.Rows[0].Title);
            Assert.Equal("Se buscará por artista y título", result.Rows[1].StatusMessage);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task MarksRowsWithoutEnoughInformationForReview()
    {
        var path = Path.Combine(Path.GetTempPath(), $"set-snatcher-{Guid.NewGuid():N}.csv");
        await File.WriteAllTextAsync(path, "title,artist\nTrack,\n");

        try
        {
            var result = await new CsvImportParser().ParseAsync(path);
            Assert.Equal(0, result.ValidCount);
            Assert.Equal(1, result.ReviewCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ParsesOfficialExportifyColumnsAndNeverTreatsSpotifyUriAsDownloadUrl()
    {
        var path = Path.Combine(Path.GetTempPath(), "Summer Set.csv");
        await File.WriteAllTextAsync(path,
            "Track URI,Track Name,Artist Name(s),Album Name,Track Duration (ms),ISRC\n" +
            "spotify:track:abc123,Delilah (pull me out of this),Fred again..,Actual Life 3,250000,GBUM72206555\n");

        try
        {
            var result = await new CsvImportParser().ParseAsync(path);
            var row = Assert.Single(result.Rows);

            Assert.True(result.IsExportify);
            Assert.Equal("Summer Set", result.SourceName);
            Assert.Equal("spotify:track:abc123", row.SpotifyUri);
            Assert.Null(row.Url);
            Assert.Equal("Actual Life 3", row.Album);
            Assert.Equal("GBUM72206555", row.Isrc);
            Assert.Equal(TimeSpan.FromSeconds(250), row.Duration);
            Assert.True(row.IsValid);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SpotifyWebUrlIsReferenceRatherThanDownloadTarget()
    {
        var path = Path.Combine(Path.GetTempPath(), $"set-snatcher-{Guid.NewGuid():N}.csv");
        await File.WriteAllTextAsync(path,
            "Track Name,Artist,URL\nTrack,Artist,https://open.spotify.com/track/abc123\n");

        try
        {
            var row = Assert.Single((await new CsvImportParser().ParseAsync(path)).Rows);
            Assert.Null(row.Url);
            Assert.Equal("https://open.spotify.com/track/abc123", row.SpotifyUri);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
