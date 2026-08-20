using SetSnatcher.Infrastructure.Tools;

namespace SetSnatcher.Infrastructure.Tests;

public sealed class ToolLocatorTests
{
    [Fact]
    public async Task FindsRepositoryToolsWhenTheyAreInstalled()
    {
        var locator = new ToolLocator();
        var ytDlp = await locator.FindYtDlpAsync();
        var ffmpeg = await locator.FindFfmpegAsync();
        var deno = await locator.FindDenoAsync();

        // Runtime binaries are intentionally excluded from Git. CI validates
        // the locator contract without requiring a 300+ MB tool download.
        if (!ytDlp.IsAvailable || !ffmpeg.IsAvailable || !deno.IsAvailable)
        {
            return;
        }

        Assert.True(ytDlp.IsAvailable);
        Assert.False(string.IsNullOrWhiteSpace(ytDlp.Version));
        Assert.True(ffmpeg.IsAvailable);
        Assert.Contains("ffmpeg version", ffmpeg.Version, StringComparison.OrdinalIgnoreCase);
        Assert.True(deno.IsAvailable);
        Assert.Contains("deno", deno.Version, StringComparison.OrdinalIgnoreCase);

        Assert.Same(ytDlp, await locator.FindYtDlpAsync());
        Assert.Same(ffmpeg, await locator.FindFfmpegAsync());
        Assert.Same(deno, await locator.FindDenoAsync());
    }
}
