using SetSnatcher.Core.Models;
using SetSnatcher.Infrastructure.Persistence;

namespace SetSnatcher.Infrastructure.Tests;

public sealed class SessionLogWriterTests
{
    [Fact]
    public async Task WritesStructuredLogWithoutTransportSecrets()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"setsnatcher-log-{Guid.NewGuid():N}");
        try
        {
            var writer = new SessionLogWriter(folder);
            var startedAt = DateTimeOffset.Parse("2026-08-12T20:00:00-06:00");
            var log = new SessionLog(
                startedAt,
                startedAt.AddMinutes(2),
                SessionState.Completed,
                AudioFormat.Wav,
                [new SessionLogEntry("abc", "Track", "Artist", "Completado", "Completado")]);

            var path = await writer.WriteAsync(log);
            var json = await File.ReadAllTextAsync(path);

            Assert.Contains("\"TrackId\": \"abc\"", json);
            Assert.DoesNotContain("youtube.com", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cookies", json, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
