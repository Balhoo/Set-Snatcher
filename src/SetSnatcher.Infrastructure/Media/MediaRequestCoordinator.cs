using System.Globalization;
using System.Text.RegularExpressions;

namespace SetSnatcher.Infrastructure.Media;

public enum MediaRequestService
{
    SoundCloud,
    YouTube
}

/// <summary>
/// Coordinates extractor processes that share the same remote rate limit.
/// A single instance must be shared by analyzers and downloaders in the app.
/// </summary>
public sealed partial class MediaRequestCoordinator
{
    private readonly ServiceGate _soundCloud = new(TimeSpan.FromSeconds(2));
    private readonly ServiceGate _youTube = new(TimeSpan.FromSeconds(7));

    public async ValueTask<IAsyncDisposable> AcquireAsync(
        MediaRequestService service,
        CancellationToken cancellationToken = default)
    {
        var gate = GetGate(service);
        await gate.Semaphore.WaitAsync(cancellationToken);
        try
        {
            while (true)
            {
                TimeSpan remaining;
                lock (gate.SyncRoot)
                {
                    remaining = gate.NotBefore - DateTimeOffset.UtcNow;
                }

                if (remaining <= TimeSpan.Zero)
                {
                    return new Lease(gate.Semaphore);
                }

                await Task.Delay(remaining, cancellationToken);
            }
        }
        catch
        {
            gate.Semaphore.Release();
            throw;
        }
    }

    public TimeSpan ReportRateLimit(MediaRequestService service, string error)
    {
        var gate = GetGate(service);
        lock (gate.SyncRoot)
        {
            gate.ConsecutiveRateLimits++;
            var delay = CalculateBackoff(error, gate.ConsecutiveRateLimits, DateTimeOffset.UtcNow);
            var candidate = DateTimeOffset.UtcNow + delay;
            if (candidate > gate.NotBefore)
            {
                gate.NotBefore = candidate;
            }
            return delay;
        }
    }

    public void ReportCompleted(MediaRequestService service, bool successful)
    {
        var gate = GetGate(service);
        lock (gate.SyncRoot)
        {
            if (successful)
            {
                gate.ConsecutiveRateLimits = 0;
            }

            var candidate = DateTimeOffset.UtcNow + gate.MinimumInterval;
            if (candidate > gate.NotBefore)
            {
                gate.NotBefore = candidate;
            }
        }
    }

    public TimeSpan GetRemainingDelay(MediaRequestService service)
    {
        var gate = GetGate(service);
        lock (gate.SyncRoot)
        {
            var remaining = gate.NotBefore - DateTimeOffset.UtcNow;
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }

    public static bool IsRateLimitError(string? message) =>
        !string.IsNullOrWhiteSpace(message)
        && (message.Contains("HTTP Error 429", StringComparison.OrdinalIgnoreCase)
            || message.Contains("429: Too Many Requests", StringComparison.OrdinalIgnoreCase)
            || message.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase)
            || message.Contains("API rate limit", StringComparison.OrdinalIgnoreCase));

    public static TimeSpan CalculateBackoff(
        string? error,
        int consecutiveRateLimits,
        DateTimeOffset now)
    {
        var retryAfter = ParseRetryAfter(error, now);
        if (retryAfter is not null)
        {
            return Clamp(retryAfter.Value, TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(10));
        }

        var exponent = Math.Clamp(consecutiveRateLimits - 1, 0, 5);
        var seconds = 15 * Math.Pow(2, exponent);
        return TimeSpan.FromSeconds(Math.Min(seconds, 300));
    }

    private static TimeSpan? ParseRetryAfter(string? error, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return null;
        }

        var secondsMatch = RetryAfterSeconds().Match(error);
        if (secondsMatch.Success
            && int.TryParse(secondsMatch.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
        {
            return TimeSpan.FromSeconds(seconds);
        }

        var resetMatch = SoundCloudResetTime().Match(error);
        if (resetMatch.Success)
        {
            var value = resetMatch.Groups[1].Value;
            if (value.Length >= 5 && value[^3] != ':')
            {
                value = value.Insert(value.Length - 2, ":");
            }

            if (DateTimeOffset.TryParseExact(
                value,
                "yyyy/MM/dd HH:mm:ss zzz",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var resetTime))
            {
                return resetTime - now;
            }
        }

        return null;
    }

    private ServiceGate GetGate(MediaRequestService service) => service switch
    {
        MediaRequestService.SoundCloud => _soundCloud,
        MediaRequestService.YouTube => _youTube,
        _ => throw new ArgumentOutOfRangeException(nameof(service), service, null)
    };

    private static TimeSpan Clamp(TimeSpan value, TimeSpan minimum, TimeSpan maximum) =>
        value < minimum ? minimum : value > maximum ? maximum : value;

    private sealed class ServiceGate(TimeSpan minimumInterval)
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);
        public object SyncRoot { get; } = new();
        public TimeSpan MinimumInterval { get; } = minimumInterval;
        public DateTimeOffset NotBefore { get; set; } = DateTimeOffset.MinValue;
        public int ConsecutiveRateLimits { get; set; }
    }

    private sealed class Lease(SemaphoreSlim semaphore) : IAsyncDisposable
    {
        private SemaphoreSlim? _semaphore = semaphore;

        public ValueTask DisposeAsync()
        {
            Interlocked.Exchange(ref _semaphore, null)?.Release();
            return ValueTask.CompletedTask;
        }
    }

    [GeneratedRegex(@"retry[- ]after(?:\s+header)?\s*[:=]?\s*(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex RetryAfterSeconds();

    [GeneratedRegex(@"reset_time""?\s*[:=]\s*""?([0-9]{4}/[0-9]{2}/[0-9]{2}\s+[0-9]{2}:[0-9]{2}:[0-9]{2}\s+[+-][0-9]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex SoundCloudResetTime();
}
