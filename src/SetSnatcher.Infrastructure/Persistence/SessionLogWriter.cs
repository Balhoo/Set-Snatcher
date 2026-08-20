using System.Text.Json;
using SetSnatcher.Core.Models;

namespace SetSnatcher.Infrastructure.Persistence;

public sealed class SessionLogWriter(string folderPath)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public async Task<string> WriteAsync(SessionLog log, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(folderPath);
        var fileName = $"session-{log.StartedAt:yyyyMMdd-HHmmss}.json";
        var destination = Path.Combine(folderPath, fileName);
        var temporary = destination + $".{Guid.NewGuid():N}.tmp";

        await using (var stream = new FileStream(
            temporary,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            4096,
            FileOptions.Asynchronous))
        {
            await JsonSerializer.SerializeAsync(stream, log, JsonOptions, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }

        File.Move(temporary, destination, overwrite: true);
        return destination;
    }
}
