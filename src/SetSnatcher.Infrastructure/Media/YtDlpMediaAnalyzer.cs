using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using SetSnatcher.Core.Contracts;
using SetSnatcher.Core.Models;
using SetSnatcher.Infrastructure.Tools;
using SetSnatcher.Infrastructure.Security;

namespace SetSnatcher.Infrastructure.Media;

public sealed class YtDlpMediaAnalyzer(
    ToolLocator toolLocator,
    MediaRequestCoordinator? requestCoordinator = null) : IMediaAnalyzer
{
    private const int SoundCloudResolutionBatchSize = 40;
    private const int SoundCloudResolutionConcurrency = 1;
    private const int RateLimitAttempts = 3;
    private readonly MediaRequestCoordinator _requestCoordinator = requestCoordinator ?? new();

    public async Task<MediaInputProbe> ProbeAsync(
        string input,
        AudioFormat format,
        string? cookiesPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new ArgumentException("Ingresa un enlace.", nameof(input));
        }

        var installation = await toolLocator.FindYtDlpAsync(cancellationToken);
        if (!installation.IsAvailable)
        {
            throw new FileNotFoundException("No se encontró yt-dlp. Abre Configuración para comprobar las herramientas.");
        }

        await using var cookieLease = await CookieFileLease.CreateAsync(cookiesPath, cancellationToken);
        var arguments = new List<string>
        {
            "--dump-single-json", "--flat-playlist", "--ignore-errors", "--no-warnings"
        };
        AddCookies(arguments, cookieLease.Path);
        AddSoundCloudRequestPolicy(arguments, input);
        arguments.Add(input.Trim());

        var result = await RunCoordinatedProcessAsync(
            ResolveRequestService(input),
            () => ProcessRunner.RunAsync(installation.ExecutablePath!, arguments, cancellationToken),
            cancellationToken);
        if (string.IsNullOrWhiteSpace(result.StandardOutput)
            || result.StandardOutput.Trim().Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(SanitizeError(result.StandardError));
        }

        return ParseProbe(result.StandardOutput, format);
    }

    public async Task<IReadOnlyList<TrackItem>> AnalyzeAsync(string input, AudioFormat format, CancellationToken cancellationToken = default)
        => await AnalyzeAsync(input, format, null, cancellationToken);

    public async Task<IReadOnlyList<TrackItem>> AnalyzeAsync(
        string input,
        AudioFormat format,
        string? cookiesPath,
        CancellationToken cancellationToken = default)
        => await AnalyzeAsync(input, format, cookiesPath, "YouTube", cancellationToken);

    public async Task<IReadOnlyList<TrackItem>> AnalyzeAsync(
        string input,
        AudioFormat format,
        string? cookiesPath,
        string searchSource,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new ArgumentException("Ingresa un enlace o una búsqueda.", nameof(input));
        }

        var installation = await toolLocator.FindYtDlpAsync(cancellationToken);
        if (!installation.IsAvailable)
        {
            throw new FileNotFoundException("No se encontró yt-dlp. Abre Configuración para comprobar las herramientas.");
        }

        var expression = BuildExpression(input, searchSource);
        var isSearch = !Uri.TryCreate(input.Trim(), UriKind.Absolute, out _);

        await using var cookieLease = await CookieFileLease.CreateAsync(cookiesPath, cancellationToken);
        var arguments = new List<string>
        {
            // Full playlist entries are intentional. Flat entries can omit the
            // SoundCloud webpage URL and leave only an extractor-specific ID.
            "--dump-single-json", "--ignore-errors", "--no-warnings"
        };
        if (isSearch)
        {
            // Search results only need title, artist, duration and URL for
            // ranking. Extracting every candidate's formats is much slower.
            arguments.Add("--flat-playlist");
        }
        AddCookies(arguments, cookieLease.Path);
        AddSoundCloudRequestPolicy(arguments, input);
        arguments.Add(expression);

        var result = await RunCoordinatedProcessAsync(
            ResolveRequestService(input, isSearch),
            () => ProcessRunner.RunAsync(installation.ExecutablePath!, arguments, cancellationToken),
            cancellationToken);

        if (string.IsNullOrWhiteSpace(result.StandardOutput)
            || result.StandardOutput.Trim().Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(SanitizeError(result.StandardError));
        }

        using var document = JsonDocument.Parse(result.StandardOutput);
        var root = document.RootElement;
        var isCollection = root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array;
        var items = isCollection
            ? entries.EnumerateArray().Where(static item => item.ValueKind == JsonValueKind.Object).ToArray()
            : [root];
        var collectionName = isCollection ? ReadString(root, "title") : null;

        var tracks = items.Select((item, index) => ToTrack(item, index, format, collectionName))
            .Where(track => !string.IsNullOrWhiteSpace(track.WebUrl))
            .ToArray();
        if (tracks.Length == 0)
        {
            throw new InvalidOperationException(SanitizeError(result.StandardError));
        }
        return tracks;
    }

    public static string BuildExpression(string input, string searchSource)
    {
        var trimmed = input.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out _))
        {
            return trimmed;
        }
        if (trimmed.StartsWith("ytsearch", StringComparison.OrdinalIgnoreCase)
            && trimmed.Contains(':'))
        {
            return trimmed;
        }

        // music.youtube.com and youtube.com share the same media catalog and
        // watch URLs. The site: operator is not understood reliably by the
        // YouTube search extractor and usually forces a second empty request.
        return $"ytsearch5:{trimmed}";
    }

    public async Task<SoundCloudTrackResolution> InspectSoundCloudTrackAsync(
        TrackItem track,
        string? cookiesPath,
        CancellationToken cancellationToken = default)
    {
        var installation = await toolLocator.FindYtDlpAsync(cancellationToken);
        if (!installation.IsAvailable)
        {
            throw new FileNotFoundException("No se encontró yt-dlp. Abre Configuración para comprobar las herramientas.");
        }

        TrackItem? metadata = null;
        await using var cookieLease = await CookieFileLease.CreateAsync(cookiesPath, cancellationToken);
        string error;
        await using (await _requestCoordinator.AcquireAsync(MediaRequestService.SoundCloud, cancellationToken))
        {
            error = await ResolveSoundCloudBatchAsync(
                installation.ExecutablePath!,
                [track],
                cookieLease.Path,
                resolved => metadata = resolved,
                cancellationToken);
            if (MediaRequestCoordinator.IsRateLimitError(error))
            {
                _requestCoordinator.ReportRateLimit(MediaRequestService.SoundCloud, error);
            }
            else
            {
                _requestCoordinator.ReportCompleted(MediaRequestService.SoundCloud, metadata is not null);
            }
        }
        if (metadata is not null && !ContainsTrackDrmError(track.Id, error))
        {
            return new(metadata, SoundCloudResolutionStatus.Resolved);
        }
        return ClassifySoundCloudFailure(metadata ?? track, error);
    }

    public static MediaInputSummary ParseSummary(string json)
        => ParseProbe(json, AudioFormat.Wav).Summary;

    public static MediaInputProbe ParseProbe(string json, AudioFormat format)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("yt-dlp no devolvió metadatos válidos para este enlace.");
        }
        var isCollection = root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array;
        var count = ReadInt(root, "playlist_count")
            ?? ReadInt(root, "n_entries")
            ?? (isCollection ? entries.GetArrayLength() : 1);
        var title = ReadString(root, "title") ?? (isCollection ? "Playlist sin título" : "Pista sin título");
        var summary = new MediaInputSummary(title, ResolveSource(root), Math.Max(0, count), isCollection);
        var flatItems = isCollection
            ? entries.EnumerateArray()
                .Where(static item => item.ValueKind == JsonValueKind.Object)
                .Select((item, index) => ToFlatTrack(item, index, format, title, summary.Source))
                .Where(track => !string.IsNullOrWhiteSpace(track.WebUrl))
                .ToArray()
            : [];
        return new(summary, flatItems);
    }

    public async Task<IReadOnlyList<SoundCloudTrackResolution>> ResolveSoundCloudReferencesAsync(
        IReadOnlyList<TrackItem> tracks,
        string? cookiesPath,
        IProgress<TrackResolutionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var unresolved = tracks.Where(IsUnresolvedSoundCloudReference).ToArray();
        if (unresolved.Length == 0)
        {
            return [];
        }

        var installation = await toolLocator.FindYtDlpAsync(cancellationToken);
        if (!installation.IsAvailable)
        {
            throw new FileNotFoundException("No se encontró yt-dlp. Abre Configuración para comprobar las herramientas.");
        }

        var batches = unresolved.Chunk(SoundCloudResolutionBatchSize).ToArray();
        var resolved = new ConcurrentDictionary<string, TrackItem>(StringComparer.OrdinalIgnoreCase);
        var failures = new ConcurrentDictionary<string, SoundCloudTrackResolution>(StringComparer.OrdinalIgnoreCase);
        var resolvedCount = 0;
        await Parallel.ForEachAsync(
            batches,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = SoundCloudResolutionConcurrency,
                CancellationToken = cancellationToken
            },
            async (batch, token) =>
            {
                await using var cookieLease = await CookieFileLease.CreateAsync(cookiesPath, token);
                var batchErrors = new List<string>();
                for (var attempt = 1; attempt <= RateLimitAttempts; attempt++)
                {
                    var pendingBatch = batch.Where(track => !resolved.ContainsKey(track.Id)).ToArray();
                    if (pendingBatch.Length == 0)
                    {
                        break;
                    }

                    string attemptError;
                    await using (await _requestCoordinator.AcquireAsync(MediaRequestService.SoundCloud, token))
                    {
                        attemptError = await ResolveSoundCloudBatchAsync(
                            installation.ExecutablePath!,
                            pendingBatch,
                            cookieLease.Path,
                            track =>
                            {
                                if (resolved.TryAdd(track.Id, track))
                                {
                                    var current = Interlocked.Increment(ref resolvedCount);
                                    progress?.Report(new(current, unresolved.Length, track));
                                }
                            },
                            token);
                        if (MediaRequestCoordinator.IsRateLimitError(attemptError))
                        {
                            _requestCoordinator.ReportRateLimit(MediaRequestService.SoundCloud, attemptError);
                        }
                        else
                        {
                            _requestCoordinator.ReportCompleted(MediaRequestService.SoundCloud, successful: true);
                        }
                    }

                    batchErrors.Add(attemptError);
                    if (!MediaRequestCoordinator.IsRateLimitError(attemptError))
                    {
                        break;
                    }
                }

                var batchError = string.Join(Environment.NewLine, batchErrors);
                foreach (var track in batch)
                {
                    if (resolved.TryGetValue(track.Id, out var identified)
                        && !ContainsTrackDrmError(track.Id, batchError))
                    {
                        continue;
                    }

                    resolved.TryRemove(track.Id, out var metadataTrack);
                    failures[track.Id] = ClassifySoundCloudFailure(metadataTrack ?? track, batchError);
                }
            });
        return unresolved.Select(track => resolved.TryGetValue(track.Id, out var identified)
                ? new SoundCloudTrackResolution(identified, SoundCloudResolutionStatus.Resolved)
                : failures.GetValueOrDefault(track.Id)
                    ?? new SoundCloudTrackResolution(
                        track with { State = TrackState.Warning, StatusDetail = "No se pudo identificar en este intento." },
                        SoundCloudResolutionStatus.Failed,
                        "No se pudo identificar en este intento."))
            .ToArray();
    }

    public static bool IsUnresolvedSoundCloudReference(TrackItem track) =>
        string.Equals(track.Source, "SoundCloud", StringComparison.OrdinalIgnoreCase)
        && Uri.TryCreate(track.WebUrl, UriKind.Absolute, out var uri)
        && (uri.Host.Equals("api.soundcloud.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("api-v2.soundcloud.com", StringComparison.OrdinalIgnoreCase));

    private static async Task<string> ResolveSoundCloudBatchAsync(
        string executable,
        IReadOnlyList<TrackItem> batch,
        string? cookiesPath,
        Action<TrackItem> onResolved,
        CancellationToken cancellationToken)
    {
        var originals = batch.ToDictionary(track => track.Id, StringComparer.OrdinalIgnoreCase);
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        string[] fixedArguments =
        [
            "--skip-download", "--ignore-errors", "--ignore-no-formats-error", "--no-playlist",
            "--sleep-requests", "1", "--retries", "5", "--extractor-retries", "5",
            "--retry-sleep", "http:linear=30::120",
            "--retry-sleep", "extractor:linear=30::120",
            "--print", "after_video:%(id)s\t%(uploader)s\t%(title)s\t%(duration)s\t%(webpage_url)s"
        ];
        foreach (var argument in fixedArguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
        if (!string.IsNullOrWhiteSpace(cookiesPath))
        {
            startInfo.ArgumentList.Add("--cookies");
            startInfo.ArgumentList.Add(cookiesPath);
        }
        foreach (var track in batch)
        {
            startInfo.ArgumentList.Add(track.WebUrl!);
        }

        using var process = new Process { StartInfo = startInfo };
        process.Start();
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            while (await process.StandardOutput.ReadLineAsync(cancellationToken) is { } line)
            {
                var values = line.Split('\t', 5);
                if (values.Length != 5 || !originals.TryGetValue(values[0], out var original))
                {
                    continue;
                }
                var duration = double.TryParse(values[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
                    ? TimeSpan.FromSeconds(seconds)
                    : (TimeSpan?)null;
                var track = original with
                {
                    Artist = NormalizePrintedValue(values[1]),
                    Title = NormalizePrintedValue(values[2]) ?? "Pista sin título",
                    Duration = duration,
                    WebUrl = NormalizePrintedValue(values[4]),
                    State = TrackState.Queued
                };
                onResolved(track);
            }
            await process.WaitForExitAsync(cancellationToken);
            return await errorTask;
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
    }

    public static SoundCloudTrackResolution ClassifySoundCloudFailure(TrackItem track, string error)
    {
        var trackError = error.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.Contains(track.Id, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var scopedError = trackError.Length == 0 ? error : string.Join(' ', trackError);

        if (scopedError.Contains("DRM protected", StringComparison.OrdinalIgnoreCase))
        {
            const string detail = "Protegida con DRM; SoundCloud puede reproducirla, pero yt-dlp no puede extraerla.";
            return new(track with { State = TrackState.Warning, StatusDetail = detail }, SoundCloudResolutionStatus.DrmProtected, detail);
        }
        if (error.Contains("429", StringComparison.OrdinalIgnoreCase)
            || error.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase)
            || error.Contains("API rate limit", StringComparison.OrdinalIgnoreCase))
        {
            const string detail = "Límite temporal de SoundCloud; espera y reintenta las pendientes.";
            return new(track with { State = TrackState.Resolving, StatusDetail = detail }, SoundCloudResolutionStatus.RateLimited, detail);
        }
        if (scopedError.Contains("not available in your country", StringComparison.OrdinalIgnoreCase)
            || scopedError.Contains("not available from your location", StringComparison.OrdinalIgnoreCase)
            || scopedError.Contains("geo-restricted", StringComparison.OrdinalIgnoreCase))
        {
            const string detail = "SoundCloud restringe esta pista en tu región.";
            return new(track with { State = TrackState.Warning, StatusDetail = detail }, SoundCloudResolutionStatus.RegionRestricted, detail);
        }

        const string fallback = "No se pudo identificar en este intento; puedes reintentarla.";
        return new(track with { State = TrackState.Warning, StatusDetail = fallback }, SoundCloudResolutionStatus.Failed, fallback);
    }

    private static bool ContainsTrackDrmError(string trackId, string error) =>
        error.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Any(line => line.Contains(trackId, StringComparison.OrdinalIgnoreCase)
                && line.Contains("DRM protected", StringComparison.OrdinalIgnoreCase));

    private static string? NormalizePrintedValue(string value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("NA", StringComparison.OrdinalIgnoreCase)
            ? null
            : value;

    private static TrackItem ToFlatTrack(
        JsonElement item,
        int index,
        AudioFormat format,
        string collectionName,
        string collectionSource)
    {
        var id = ReadString(item, "id") ?? $"track-{index + 1}";
        var rawUrl = ReadString(item, "webpage_url") ?? ReadString(item, "url");
        var source = ResolveSource(item);
        if (source == "YouTube" && collectionSource == "SoundCloud")
        {
            source = collectionSource;
        }
        var title = ReadString(item, "title") ?? LabelFromUrl(rawUrl, "Pista sin título");
        var artist = ReadString(item, "artist")
            ?? ReadString(item, "uploader")
            ?? ArtistFromUrl(rawUrl);
        TimeSpan? duration = item.TryGetProperty("duration", out var durationElement) && durationElement.TryGetDouble(out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : null;
        var state = IsSoundCloudApiUrl(rawUrl) ? TrackState.Resolving : TrackState.Queued;
        if (state == TrackState.Resolving)
        {
            title = "Pendiente de identificar";
            artist = null;
        }
        return new(id, source, title, artist, duration, rawUrl, format, State: state, CollectionName: collectionName);
    }

    private static bool IsSoundCloudApiUrl(string? rawUrl) =>
        Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri)
        && (uri.Host.Equals("api.soundcloud.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("api-v2.soundcloud.com", StringComparison.OrdinalIgnoreCase));

    private static string LabelFromUrl(string? rawUrl, string fallback)
    {
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri))
        {
            return fallback;
        }
        var slug = uri.Segments.LastOrDefault()?.Trim('/') ?? string.Empty;
        return HumanizeSlug(slug, fallback);
    }

    private static string? ArtistFromUrl(string? rawUrl)
    {
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) || uri.Segments.Length < 2)
        {
            return null;
        }
        return HumanizeSlug(uri.Segments[1].Trim('/'), string.Empty);
    }

    private static string HumanizeSlug(string value, string fallback)
    {
        var decoded = Uri.UnescapeDataString(value).Replace('-', ' ').Replace('_', ' ').Trim();
        if (string.IsNullOrWhiteSpace(decoded))
        {
            return fallback;
        }
        return System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(decoded);
    }

    private async Task<ProcessResult> RunCoordinatedProcessAsync(
        MediaRequestService? service,
        Func<Task<ProcessResult>> run,
        CancellationToken cancellationToken)
    {
        if (service is null)
        {
            return await run();
        }

        ProcessResult? lastResult = null;
        for (var attempt = 1; attempt <= RateLimitAttempts; attempt++)
        {
            await using (await _requestCoordinator.AcquireAsync(service.Value, cancellationToken))
            {
                lastResult = await run();
                if (MediaRequestCoordinator.IsRateLimitError(lastResult.StandardError))
                {
                    _requestCoordinator.ReportRateLimit(service.Value, lastResult.StandardError);
                }
                else
                {
                    _requestCoordinator.ReportCompleted(service.Value, lastResult.ExitCode == 0);
                    return lastResult;
                }
            }
        }

        return lastResult!;
    }

    private static MediaRequestService? ResolveRequestService(string input, bool isSearch = false)
    {
        if (isSearch)
        {
            return MediaRequestService.YouTube;
        }

        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var uri))
        {
            return MediaRequestService.YouTube;
        }

        if (uri.Host.EndsWith("soundcloud.com", StringComparison.OrdinalIgnoreCase))
        {
            return MediaRequestService.SoundCloud;
        }

        if (uri.Host.EndsWith("youtube.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase))
        {
            return MediaRequestService.YouTube;
        }

        return null;
    }

    private static void AddCookies(List<string> arguments, string? cookiesPath)
    {
        if (string.IsNullOrWhiteSpace(cookiesPath))
        {
            return;
        }
        arguments.AddRange(["--cookies", cookiesPath]);
    }

    private static void AddSoundCloudRequestPolicy(List<string> arguments, string input)
    {
        if (Uri.TryCreate(input.Trim(), UriKind.Absolute, out var uri)
            && uri.Host.EndsWith("soundcloud.com", StringComparison.OrdinalIgnoreCase))
        {
            arguments.AddRange([
                "--sleep-requests", "1",
                "--retries", "3",
                "--retry-sleep", "http:linear=5::15"
            ]);
        }
    }

    private static TrackItem ToTrack(JsonElement item, int index, AudioFormat format, string? collectionName)
    {
        var id = ReadString(item, "id") ?? $"track-{index + 1}";
        var title = ReadString(item, "title") ?? "Pista sin título";
        var artist = ReadString(item, "artist") ?? ReadString(item, "uploader") ?? ReadString(item, "channel");
        var source = ResolveSource(item);
        var rawUrl = ReadString(item, "webpage_url") ?? ReadString(item, "original_url") ?? ReadString(item, "url");
        var url = Uri.TryCreate(rawUrl, UriKind.Absolute, out _)
            ? rawUrl
            : source == "YouTube" && !string.IsNullOrWhiteSpace(id)
                ? $"https://www.youtube.com/watch?v={id}"
                : null;
        TimeSpan? duration = item.TryGetProperty("duration", out var durationElement) && durationElement.TryGetDouble(out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : null;

        return new(id, source, title, artist, duration, url, format, CollectionName: collectionName);
    }

    private static string ResolveSource(JsonElement item)
    {
        var extractor = ReadString(item, "extractor_key") ?? ReadString(item, "extractor") ?? string.Empty;
        var webpageUrl = ReadString(item, "webpage_url") ?? ReadString(item, "original_url") ?? string.Empty;
        if (extractor.Contains("soundcloud", StringComparison.OrdinalIgnoreCase)
            || webpageUrl.Contains("soundcloud.com", StringComparison.OrdinalIgnoreCase))
        {
            return "SoundCloud";
        }

        return "YouTube";
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static int? ReadInt(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property) && property.TryGetInt32(out var value)
            ? value
            : null;

    private static string SanitizeError(string error)
    {
        var message = string.Join(' ', error.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        if (message.Contains("Permission denied", StringComparison.OrdinalIgnoreCase))
        {
            return "No se pudo preparar una copia temporal de las cookies. Vuelve a guardarlas desde Configuración.";
        }
        if (message.Contains("429", StringComparison.OrdinalIgnoreCase)
            || message.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase))
        {
            return "SoundCloud limitó temporalmente las solicitudes. Espera unos minutos e inténtalo de nuevo.";
        }
        if (message.Contains("DRM protected", StringComparison.OrdinalIgnoreCase))
        {
            return "La playlist no contiene pistas descargables disponibles para esta sesión. Algunas entradas están protegidas o no están disponibles.";
        }
        if (message.Contains("not available in your country", StringComparison.OrdinalIgnoreCase)
            || message.Contains("not available from your location", StringComparison.OrdinalIgnoreCase)
            || message.Contains("geo-restricted", StringComparison.OrdinalIgnoreCase))
        {
            return "El contenido no está disponible en tu región. Set Snatcher no modifica ni evade restricciones geográficas.";
        }
        if (string.IsNullOrWhiteSpace(message))
        {
            return "yt-dlp no pudo analizar la entrada.";
        }
        return message.Length <= 500 ? message : $"{message[..497]}…";
    }
}
