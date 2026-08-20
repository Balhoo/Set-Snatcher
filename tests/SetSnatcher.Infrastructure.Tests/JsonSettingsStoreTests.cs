using SetSnatcher.Core.Models;
using SetSnatcher.Infrastructure.Persistence;

namespace SetSnatcher.Infrastructure.Tests;

public sealed class JsonSettingsStoreTests
{
    [Fact]
    public async Task SettingsRoundTripPreservesSemanticValues()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"set-snatcher-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.v1.json");

        try
        {
            var store = new JsonSettingsStore(path);
            var expected = new AppSettings
            {
                Format = AudioFormat.Flac,
                DestinationFolder = @"D:\DJ\Set Snatcher",
                CreateSessionFolder = false,
                NormalizeVolume = true,
                KeepOriginal = true,
                EmbedMetadata = false,
                EmbedArtwork = false,
                CookiesPath = @"D:\DJ\cookies.txt"
            };
            await store.SaveAsync(expected);
            var actual = await store.LoadAsync();

            Assert.Equal(expected, actual);
            Assert.False(File.Exists($"{path}.tmp"));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
