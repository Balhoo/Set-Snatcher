using SetSnatcher.Infrastructure.Media;

namespace SetSnatcher.Infrastructure.Tests;

public sealed class MediaRequestCoordinatorTests
{
    [Theory]
    [InlineData("HTTP Error 429: Too Many Requests")]
    [InlineData("API rate limit exceeded")]
    [InlineData("429: Too Many Requests")]
    public void IsRateLimitError_RecognizesCommonMessages(string message)
    {
        Assert.True(MediaRequestCoordinator.IsRateLimitError(message));
    }

    [Fact]
    public void CalculateBackoff_UsesExponentialDelayAndCapsIt()
    {
        var now = DateTimeOffset.UtcNow;

        Assert.Equal(TimeSpan.FromSeconds(15), MediaRequestCoordinator.CalculateBackoff(null, 1, now));
        Assert.Equal(TimeSpan.FromSeconds(30), MediaRequestCoordinator.CalculateBackoff(null, 2, now));
        Assert.Equal(TimeSpan.FromMinutes(5), MediaRequestCoordinator.CalculateBackoff(null, 8, now));
    }

    [Fact]
    public void CalculateBackoff_RespectsRetryAfterSeconds()
    {
        var delay = MediaRequestCoordinator.CalculateBackoff(
            "HTTP 429; Retry-After: 87",
            1,
            DateTimeOffset.UtcNow);

        Assert.Equal(TimeSpan.FromSeconds(87), delay);
    }

    [Fact]
    public void CalculateBackoff_UsesSoundCloudResetTime()
    {
        var now = new DateTimeOffset(2026, 8, 13, 12, 0, 0, TimeSpan.Zero);
        var delay = MediaRequestCoordinator.CalculateBackoff(
            "{\"reset_time\":\"2026/08/13 12:03:00 +0000\"}",
            1,
            now);

        Assert.Equal(TimeSpan.FromMinutes(3), delay);
    }

    [Fact]
    public async Task AcquireAsync_SerializesRequestsForSameService()
    {
        var coordinator = new MediaRequestCoordinator();
        await using var first = await coordinator.AcquireAsync(MediaRequestService.SoundCloud);

        var secondTask = coordinator.AcquireAsync(MediaRequestService.SoundCloud).AsTask();
        await Task.Delay(30);
        Assert.False(secondTask.IsCompleted);

        await first.DisposeAsync();
        await using var second = await secondTask;
    }
}
