using SetSnatcher.Infrastructure.Updates;

namespace SetSnatcher.Infrastructure.Tests;

public sealed class ToolUpdateCheckerTests
{
    [Theory]
    [InlineData("2026.07.04", "2026.07.04", ToolUpdateState.Current)]
    [InlineData("2026.07.04", "2026.08.01", ToolUpdateState.UpdateAvailable)]
    [InlineData("9.0.1", "9.0.1", ToolUpdateState.Current)]
    [InlineData("8.1.2", "9.0.1", ToolUpdateState.UpdateAvailable)]
    public void ComparesDateAndSemanticVersions(string installed, string latest, ToolUpdateState expected)
    {
        Assert.Equal(expected, ToolUpdateChecker.Compare("tool", installed, latest).State);
    }

    [Fact]
    public void ExtractsReleaseFromGyanVersionLine()
    {
        var version = ToolUpdateChecker.ExtractFfmpegVersion(
            "ffmpeg version 9.0.1-essentials_build-www.gyan.dev Copyright");

        Assert.Equal("9.0.1", version);
    }
}
