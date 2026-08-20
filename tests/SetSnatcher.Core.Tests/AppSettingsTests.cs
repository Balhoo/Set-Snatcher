using SetSnatcher.Core.Models;

namespace SetSnatcher.Core.Tests;

public sealed class AppSettingsTests
{
    [Fact]
    public void DefaultsAreWithinSupportedRange()
    {
        var settings = new AppSettings().Validate();
        Assert.Equal(1, AppSettings.DownloadConcurrency);
        Assert.Equal(AudioFormat.Wav, settings.Format);
    }
}
