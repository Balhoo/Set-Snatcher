namespace SetSnatcher.Infrastructure.Security;

/// <summary>
/// Gives yt-dlp a disposable, writable cookie jar. yt-dlp writes the jar back
/// when it exits, so the application-owned source file must never be passed
/// directly to the child process.
/// </summary>
public sealed class CookieFileLease : IAsyncDisposable
{
    private CookieFileLease(string? path) => Path = path;

    public string? Path { get; }

    public static async Task<CookieFileLease> CreateAsync(
        string? sourcePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return new(null);
        }

        var validation = await CookieFileValidator.ValidateAsync(sourcePath, cancellationToken);
        if (!validation.IsValid)
        {
            throw new InvalidDataException(validation.Message);
        }

        var leaseFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "SetSnatcher", "cookie-leases");
        Directory.CreateDirectory(leaseFolder);
        var leasePath = System.IO.Path.Combine(leaseFolder, $"cookies-{Guid.NewGuid():N}.txt");
        await using (var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        await using (var destination = new FileStream(leasePath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read))
        {
            await source.CopyToAsync(destination, cancellationToken);
        }
        File.SetAttributes(leasePath, FileAttributes.Normal);
        return new(leasePath);
    }

    public ValueTask DisposeAsync()
    {
        if (!string.IsNullOrWhiteSpace(Path) && File.Exists(Path))
        {
            try
            {
                File.SetAttributes(Path, FileAttributes.Normal);
                File.Delete(Path);
            }
            catch (IOException)
            {
                // A terminated child process can release the file a moment later.
            }
            catch (UnauthorizedAccessException)
            {
                // Best-effort cleanup; stale leases contain no application secrets
                // beyond the already user-supplied temporary cookie copy.
            }
        }
        return ValueTask.CompletedTask;
    }
}
