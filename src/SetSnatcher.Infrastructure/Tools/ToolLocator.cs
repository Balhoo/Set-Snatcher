using System.Diagnostics;

namespace SetSnatcher.Infrastructure.Tools;

public sealed class ToolLocator
{
    private readonly SemaphoreSlim _cacheGate = new(1, 1);
    private volatile ToolInstallation? _ytDlp;
    private volatile ToolInstallation? _ffmpeg;
    private volatile ToolInstallation? _deno;

    public async Task<ToolInstallation> FindYtDlpAsync(CancellationToken cancellationToken = default)
    {
        if (_ytDlp is not null)
        {
            return _ytDlp;
        }

        await _cacheGate.WaitAsync(cancellationToken);
        try
        {
            if (_ytDlp is not null)
            {
                return _ytDlp;
            }
            var path = FindFromAncestors(Path.Combine("assets", "yt-dlp.exe"));
            return _ytDlp = new(
                "yt-dlp",
                path,
                path is null ? null : await ReadVersionAsync(path, ["--version"], cancellationToken));
        }
        finally
        {
            _cacheGate.Release();
        }
    }

    public async Task<ToolInstallation> FindFfmpegAsync(CancellationToken cancellationToken = default)
    {
        if (_ffmpeg is not null)
        {
            return _ffmpeg;
        }

        await _cacheGate.WaitAsync(cancellationToken);
        try
        {
            if (_ffmpeg is not null)
            {
                return _ffmpeg;
            }
            var path = FindFromAncestors(Path.Combine("assets", "ffmpeg", "bin", "ffmpeg.exe"));
            var version = path is null ? null : await ReadVersionAsync(path, ["-version"], cancellationToken);
            return _ffmpeg = new(
                "FFmpeg",
                path,
                version?.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault());
        }
        finally
        {
            _cacheGate.Release();
        }
    }

    public async Task<ToolInstallation> FindDenoAsync(CancellationToken cancellationToken = default)
    {
        if (_deno is not null)
        {
            return _deno;
        }

        await _cacheGate.WaitAsync(cancellationToken);
        try
        {
            if (_deno is not null)
            {
                return _deno;
            }
            var path = FindFromAncestors(Path.Combine("assets", "deno.exe"));
            var version = path is null ? null : await ReadVersionAsync(path, ["--version"], cancellationToken);
            return _deno = new(
                "Deno",
                path,
                version?.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault());
        }
        finally
        {
            _cacheGate.Release();
        }
    }

    public void ClearCache()
    {
        _ytDlp = null;
        _ffmpeg = null;
        _deno = null;
    }

    private static string? FindFromAncestors(string relativePath)
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            var directory = new DirectoryInfo(start);
            for (var depth = 0; directory is not null && depth < 10; depth++, directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, relativePath);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static async Task<string?> ReadVersionAsync(string executable, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var result = await ProcessRunner.RunAsync(executable, arguments, cancellationToken);
        return result.ExitCode == 0 ? result.StandardOutput.Trim() : null;
    }
}
