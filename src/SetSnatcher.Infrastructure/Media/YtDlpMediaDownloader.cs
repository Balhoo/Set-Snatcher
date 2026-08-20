using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using SetSnatcher.Core.Contracts;
using SetSnatcher.Core.Models;
using SetSnatcher.Infrastructure.Tools;
using SetSnatcher.Infrastructure.Security;

namespace SetSnatcher.Infrastructure.Media;

public sealed partial class YtDlpMediaDownloader(
    ToolLocator toolLocator,
    MediaRequestCoordinator? requestCoordinator = null) : IMediaDownloader
{
    private readonly MediaRequestCoordinator _requestCoordinator = requestCoordinator ?? new();

    public async Task DownloadAsync(
        DownloadRequest request,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Track.WebUrl))
        {
            throw new InvalidOperationException("La pista no tiene una URL descargable.");
        }

        await using var cookieLease = await CookieFileLease.CreateAsync(request.CookiesPath, cancellationToken);

        var ytDlp = await toolLocator.FindYtDlpAsync(cancellationToken);
        var ffmpeg = await toolLocator.FindFfmpegAsync(cancellationToken);
        var deno = await toolLocator.FindDenoAsync(cancellationToken);
        if (!ytDlp.IsAvailable || !ffmpeg.IsAvailable)
        {
            throw new FileNotFoundException("No se encontraron yt-dlp y FFmpeg. Comprueba las herramientas en Configuración.");
        }

        Directory.CreateDirectory(request.DestinationFolder);
        var workFolder = Path.Combine(request.DestinationFolder, $".setsnatcher-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workFolder);
        var workingRequest = request with { DestinationFolder = workFolder, CookiesPath = cookieLease.Path };
        var isYouTube = IsYouTubeTrack(request.Track);
        var requestService = isYouTube
            ? MediaRequestService.YouTube
            : string.Equals(request.Track.Source, "SoundCloud", StringComparison.OrdinalIgnoreCase)
                ? MediaRequestService.SoundCloud
                : (MediaRequestService?)null;
        string?[] youtubeClients = isYouTube ? [null, "web_embedded", "android_vr"] : [null];

        try
        {
            for (var attempt = 0; attempt < youtubeClients.Length; attempt++)
            {
                ResetWorkFolder(workFolder);
                var arguments = BuildArguments(
                    workingRequest,
                    ffmpeg.ExecutablePath!,
                    deno.ExecutablePath,
                    youtubeClients[attempt]);
                var startInfo = new ProcessStartInfo
                {
                    FileName = ytDlp.ExecutablePath!,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                foreach (var argument in arguments)
                {
                    startInfo.ArgumentList.Add(argument);
                }

                if (requestService is { } delayedService)
                {
                    var remaining = _requestCoordinator.GetRemainingDelay(delayedService);
                    if (remaining > TimeSpan.FromSeconds(1))
                    {
                        progress?.Report(new(
                            TrackState.Resolving,
                            null,
                            Detail: $"{ServiceName(delayedService)} limitó solicitudes · reanudando automáticamente en {Math.Ceiling(remaining.TotalSeconds)} s"));
                    }
                }

                await using var requestLease = requestService is { } service
                    ? await _requestCoordinator.AcquireAsync(service, cancellationToken)
                    : null;
                using var process = new Process { StartInfo = startInfo };
                process.Start();
                progress?.Report(new(
                    TrackState.Downloading,
                    0,
                    Detail: attempt == 0 ? "Preparando descarga" : $"Renovando acceso de YouTube · intento {attempt + 1}"));

                var standardError = new List<string>();
                var outputTask = PumpLinesAsync(
                    process.StandardOutput,
                    line => ParseLine(line, request.Track, progress),
                    cancellationToken);
                var errorTask = PumpLinesAsync(process.StandardError, line => standardError.Add(line), cancellationToken);

                try
                {
                    await process.WaitForExitAsync(cancellationToken);
                    await Task.WhenAll(outputTask, errorTask);
                }
                catch (OperationCanceledException)
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                        await process.WaitForExitAsync(CancellationToken.None);
                    }

                    throw;
                }

                var fullError = string.Join(Environment.NewLine, standardError);
                var wasRateLimited = MediaRequestCoordinator.IsRateLimitError(fullError);
                if (requestService is { } completedService)
                {
                    if (wasRateLimited)
                    {
                        _requestCoordinator.ReportRateLimit(completedService, fullError);
                    }
                    else
                    {
                        _requestCoordinator.ReportCompleted(completedService, process.ExitCode == 0);
                    }
                }

                if (process.ExitCode == 0)
                {
                    break;
                }

                var error = SanitizeError(standardError);
                if (!isYouTube
                    || (!IsForbiddenError(error) && !wasRateLimited)
                    || attempt == youtubeClients.Length - 1)
                {
                    throw new InvalidOperationException(error);
                }

                progress?.Report(new(
                    TrackState.Resolving,
                    null,
                    Detail: wasRateLimited
                        ? "YouTube limitó solicitudes · la descarga se reanudará automáticamente"
                        : "YouTube rechazó una URL temporal · obteniendo una nueva"));
                if (!wasRateLimited)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2 * (attempt + 1)), cancellationToken);
                }
            }

            if (request.Track.Format == AudioFormat.Aiff)
            {
                progress?.Report(new(TrackState.Converting, null, Detail: "Convirtiendo a AIFF"));
                await ConvertWavToAiffAsync(workFolder, ffmpeg.ExecutablePath!, cancellationToken);
            }

            MoveProducedFiles(workFolder, request.DestinationFolder);
            progress?.Report(new(TrackState.Completed, 100, Detail: "Completado"));
        }
        catch (OperationCanceledException)
        {
            progress?.Report(new(TrackState.Cancelled, null, Detail: "Cancelada"));
            throw;
        }
        finally
        {
            if (Directory.Exists(workFolder))
            {
                try
                {
                    Directory.Delete(workFolder, recursive: true);
                }
                catch (IOException)
                {
                    // A third-party postprocessor may release its final handle a
                    // fraction later. Leaving a hidden work folder is safer than
                    // turning a successful download into a false failure.
                }
            }
        }
    }

    public static IReadOnlyList<string> BuildArguments(
        DownloadRequest request,
        string ffmpegPath,
        string? denoPath = null,
        string? youtubePlayerClient = null)
    {
        var outputTemplate = Path.Combine(request.DestinationFolder, "%(title)s.%(ext)s");
        var arguments = new List<string>
        {
            "--newline",
            "--progress",
            "--no-playlist",
            "--no-simulate",
            "--print", "before_dl:setsnatcher-metadata:%(id)s\t%(uploader)s\t%(title)s\t%(duration)s\t%(webpage_url)s",
            "--progress-template", "download:%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
            "--progress-template", "postprocess:postprocess:%(progress.postprocessor)s",
            "--ffmpeg-location", Path.GetDirectoryName(ffmpegPath)!,
            "--extract-audio",
            "--audio-format", ToYtDlpAudioFormat(request.Track.Format),
            "--output", outputTemplate
        };

        if (request.Track.Format == AudioFormat.Mp3)
        {
            arguments.AddRange(["--audio-quality", "0"]);
        }

        if (request.EmbedMetadata)
        {
            arguments.Add("--embed-metadata");
        }

        if (request.EmbedArtwork && SupportsEmbeddedArtwork(request.Track.Format))
        {
            arguments.Add("--embed-thumbnail");
        }

        if (request.NormalizeVolume)
        {
            arguments.AddRange(["--postprocessor-args", "ExtractAudio+ffmpeg:-af loudnorm"]);
        }

        if (request.KeepOriginal)
        {
            arguments.Add("--keep-video");
        }

        if (!string.IsNullOrWhiteSpace(request.CookiesPath))
        {
            arguments.AddRange(["--cookies", request.CookiesPath]);
        }

        if (string.Equals(request.Track.Source, "SoundCloud", StringComparison.OrdinalIgnoreCase))
        {
            arguments.AddRange([
                "--sleep-requests", "2",
                "--retries", "5",
                "--extractor-retries", "5",
                "--retry-sleep", "http:exp=5:60",
                "--retry-sleep", "extractor:exp=5:60"
            ]);
        }

        if (IsYouTubeTrack(request.Track))
        {
            arguments.AddRange([
                "--force-ipv4",
                "--sleep-requests", "1",
                "--retries", "5",
                "--fragment-retries", "5",
                "--extractor-retries", "3",
                "--retry-sleep", "http:linear=2::10",
                "--retry-sleep", "fragment:linear=2::10"
            ]);
            if (!string.IsNullOrWhiteSpace(denoPath))
            {
                arguments.AddRange(["--js-runtimes", $"deno:{denoPath}"]);
            }
            if (!string.IsNullOrWhiteSpace(youtubePlayerClient))
            {
                arguments.AddRange(["--extractor-args", $"youtube:player_client={youtubePlayerClient}"]);
            }
        }

        arguments.Add(request.Track.WebUrl!);
        return arguments;
    }

    private static string ToYtDlpAudioFormat(AudioFormat format) => format switch
    {
        AudioFormat.Wav => "wav",
        AudioFormat.Flac => "flac",
        AudioFormat.Mp3 => "mp3",
        AudioFormat.AacM4a => "m4a",
        AudioFormat.Aiff => "wav",
        _ => "wav"
    };

    private static bool SupportsEmbeddedArtwork(AudioFormat format) =>
        format is AudioFormat.Mp3 or AudioFormat.Flac or AudioFormat.AacM4a;

    private static bool IsYouTubeTrack(TrackItem track) =>
        string.Equals(track.Source, "YouTube", StringComparison.OrdinalIgnoreCase)
        || string.Equals(track.Source, "YouTube Music", StringComparison.OrdinalIgnoreCase);

    private static string ServiceName(MediaRequestService service) => service switch
    {
        MediaRequestService.SoundCloud => "SoundCloud",
        MediaRequestService.YouTube => "YouTube",
        _ => "El servicio"
    };

    private static bool IsForbiddenError(string message) =>
        message.Contains("HTTP Error 403", StringComparison.OrdinalIgnoreCase)
        || message.Contains("403: Forbidden", StringComparison.OrdinalIgnoreCase);

    private static void ResetWorkFolder(string workFolder)
    {
        foreach (var file in Directory.EnumerateFiles(workFolder, "*", SearchOption.TopDirectoryOnly))
        {
            File.Delete(file);
        }
        foreach (var directory in Directory.EnumerateDirectories(workFolder, "*", SearchOption.TopDirectoryOnly))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task ConvertWavToAiffAsync(
        string destinationFolder,
        string ffmpegPath,
        CancellationToken cancellationToken)
    {
        var source = new DirectoryInfo(destinationFolder)
            .EnumerateFiles("*.wav", SearchOption.TopDirectoryOnly)
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .FirstOrDefault()
            ?? throw new FileNotFoundException("No se encontró el WAV temporal para convertir a AIFF.");

        var destination = Path.ChangeExtension(source.FullName, ".aiff");
        var result = await ProcessRunner.RunAsync(
            ffmpegPath,
            ["-y", "-i", source.FullName, "-c:a", "pcm_s16be", destination],
            cancellationToken);

        if (result.ExitCode != 0 || !File.Exists(destination))
        {
            throw new InvalidOperationException("FFmpeg no pudo convertir el archivo a AIFF.");
        }

        File.Delete(source.FullName);
    }

    private static void MoveProducedFiles(string workFolder, string destinationFolder)
    {
        foreach (var source in Directory.EnumerateFiles(workFolder, "*", SearchOption.TopDirectoryOnly))
        {
            var destination = GetAvailablePath(Path.Combine(destinationFolder, Path.GetFileName(source)));
            File.Move(source, destination);
        }
    }

    private static string GetAvailablePath(string requestedPath)
    {
        if (!File.Exists(requestedPath))
        {
            return requestedPath;
        }

        var folder = Path.GetDirectoryName(requestedPath)!;
        var name = Path.GetFileNameWithoutExtension(requestedPath);
        var extension = Path.GetExtension(requestedPath);
        for (var suffix = 2; ; suffix++)
        {
            var candidate = Path.Combine(folder, $"{name} ({suffix}){extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    private static void ParseLine(
        string line,
        TrackItem originalTrack,
        IProgress<DownloadProgress>? progress)
    {
        if (TryParseIdentifiedTrack(line, originalTrack) is { } identifiedTrack)
        {
            progress?.Report(new(
                TrackState.Downloading,
                0,
                Detail: "Identificada · iniciando descarga",
                IdentifiedTrack: identifiedTrack));
        }
        else if (line.StartsWith("download:", StringComparison.Ordinal))
        {
            var values = line["download:".Length..].Split('|');
            var percentageText = values.ElementAtOrDefault(0)?.Trim().TrimEnd('%');
            var percentage = double.TryParse(percentageText, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? value
                : (double?)null;
            progress?.Report(new(
                TrackState.Downloading,
                percentage,
                values.ElementAtOrDefault(1)?.Trim(),
                values.ElementAtOrDefault(2)?.Trim(),
                "Descargando"));
        }
        else if (line.StartsWith("postprocess:", StringComparison.Ordinal))
        {
            progress?.Report(new(TrackState.Converting, null, Detail: "Convirtiendo audio"));
        }
    }

    public static TrackItem? TryParseIdentifiedTrack(string line, TrackItem originalTrack)
    {
        const string prefix = "setsnatcher-metadata:";
        if (!line.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var values = line[prefix.Length..].Split('\t', 5);
        if (values.Length != 5)
        {
            return null;
        }

        var duration = double.TryParse(values[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : originalTrack.Duration;
        return originalTrack with
        {
            Id = NormalizeMetadataValue(values[0]) ?? originalTrack.Id,
            Artist = NormalizeMetadataValue(values[1]) ?? originalTrack.Artist,
            Title = NormalizeMetadataValue(values[2]) ?? originalTrack.Title,
            Duration = duration,
            WebUrl = NormalizeMetadataValue(values[4]) ?? originalTrack.WebUrl,
            State = TrackState.Downloading
        };
    }

    private static string? NormalizeMetadataValue(string value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("NA", StringComparison.OrdinalIgnoreCase)
            ? null
            : value.Trim();

    private static async Task PumpLinesAsync(StreamReader reader, Action<string> onLine, CancellationToken cancellationToken)
    {
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            onLine(line);
        }
    }

    private static string SanitizeError(IEnumerable<string> lines)
    {
        var message = lines.LastOrDefault(line => ErrorLine().IsMatch(line))
            ?? lines.LastOrDefault()
            ?? "La descarga no pudo completarse.";
        if (IsRegionalRestriction(message))
        {
            return "No disponible en tu región. Se omitió esta pista; puedes revisar su URL original o sustituirla por una fuente autorizada.";
        }
        return message.Replace("ERROR:", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
    }

    private static bool IsRegionalRestriction(string message) =>
        message.Contains("not available in your country", StringComparison.OrdinalIgnoreCase)
        || message.Contains("not available from your location", StringComparison.OrdinalIgnoreCase)
        || message.Contains("geo-restricted", StringComparison.OrdinalIgnoreCase)
        || message.Contains("geographic restriction", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("error", RegexOptions.IgnoreCase)]
    private static partial Regex ErrorLine();
}
