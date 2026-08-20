using SetSnatcher.Core.Services;

namespace SetSnatcher.Core.Tests;

public sealed class WindowsNameSanitizerTests
{
    [Theory]
    [InlineData("Track: \"Live\"?", "Track Live")]
    [InlineData("  My/Set:*  ", "MySet")]
    [InlineData("CON", "_CON")]
    [InlineData("Artist___Track", "Artist- Track")]
    public void SanitizeProducesSafeWindowsNames(string input, string expected) =>
        Assert.Equal(expected, WindowsNameSanitizer.Sanitize(input));

    [Fact]
    public void SanitizeUsesFallbackForEmptyValue() =>
        Assert.Equal("Sin título", WindowsNameSanitizer.Sanitize("<>:*?"));
}
