using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using SetSnatcher.Infrastructure.Tools;

namespace SetSnatcher.Infrastructure.Updates;

public enum ToolUpdateState
{
    Current,
    UpdateAvailable,
    NotInstalled,
    Unavailable
}

public sealed record ToolUpdateStatus(
    string ToolName,
    string? InstalledVersion,
    string? AvailableVersion,
    ToolUpdateState State,
    string Message);

public sealed partial class ToolUpdateChecker(ToolLocator toolLocator, HttpClient? httpClient = null)
{
    private readonly HttpClient _httpClient = httpClient ?? CreateHttpClient();

    public async Task<IReadOnlyList<ToolUpdateStatus>> CheckAsync(CancellationToken cancellationToken = default)
    {
        toolLocator.ClearCache();
        var ytDlp = await toolLocator.FindYtDlpAsync(cancellationToken);
        var ffmpeg = await toolLocator.FindFfmpegAsync(cancellationToken);

        var ytDlpTask = CheckYtDlpAsync(ytDlp, cancellationToken);
        var ffmpegTask = CheckFfmpegAsync(ffmpeg, cancellationToken);
        return await Task.WhenAll(ytDlpTask, ffmpegTask);
    }

    internal async Task<ToolUpdateStatus> CheckYtDlpAsync(
        ToolInstallation installed,
        CancellationToken cancellationToken)
    {
        if (!installed.IsAvailable)
        {
            return NotInstalled("yt-dlp");
        }

        try
        {
            using var response = await _httpClient.GetAsync(
                "https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest",
                cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var latest = document.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v');
            return Compare("yt-dlp", installed.Version, latest);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            return Unavailable("yt-dlp", installed.Version);
        }
    }

    internal async Task<ToolUpdateStatus> CheckFfmpegAsync(
        ToolInstallation installed,
        CancellationToken cancellationToken)
    {
        if (!installed.IsAvailable)
        {
            return NotInstalled("FFmpeg");
        }

        try
        {
            var latest = (await _httpClient.GetStringAsync(
                "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip.ver",
                cancellationToken)).Trim();
            var current = ExtractFfmpegVersion(installed.Version);
            return Compare("FFmpeg", current, latest);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return Unavailable("FFmpeg", ExtractFfmpegVersion(installed.Version));
        }
    }

    public static ToolUpdateStatus Compare(string toolName, string? installedVersion, string? availableVersion)
    {
        if (string.IsNullOrWhiteSpace(installedVersion) || string.IsNullOrWhiteSpace(availableVersion))
        {
            return Unavailable(toolName, installedVersion);
        }

        var state = CompareVersionValues(installedVersion, availableVersion) < 0
            ? ToolUpdateState.UpdateAvailable
            : ToolUpdateState.Current;
        var message = state == ToolUpdateState.UpdateAvailable
            ? $"Actualización disponible: {availableVersion}"
            : $"Al día · {installedVersion}";
        return new(toolName, installedVersion, availableVersion, state, message);
    }

    public static string? ExtractFfmpegVersion(string? versionLine) =>
        string.IsNullOrWhiteSpace(versionLine) ? null : FfmpegVersionRegex().Match(versionLine).Groups[1].Value;

    private static int CompareVersionValues(string left, string right)
    {
        var leftValues = NumericPartRegex().Matches(left).Select(match => int.Parse(match.Value)).ToArray();
        var rightValues = NumericPartRegex().Matches(right).Select(match => int.Parse(match.Value)).ToArray();
        var length = Math.Max(leftValues.Length, rightValues.Length);
        for (var index = 0; index < length; index++)
        {
            var leftValue = index < leftValues.Length ? leftValues[index] : 0;
            var rightValue = index < rightValues.Length ? rightValues[index] : 0;
            var comparison = leftValue.CompareTo(rightValue);
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return 0;
    }

    private static ToolUpdateStatus NotInstalled(string toolName) =>
        new(toolName, null, null, ToolUpdateState.NotInstalled, "No instalado");

    private static ToolUpdateStatus Unavailable(string toolName, string? installedVersion) =>
        new(toolName, installedVersion, null, ToolUpdateState.Unavailable, "No se pudo comprobar ahora");

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SetSnatcher", "2.0"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    [GeneratedRegex(@"ffmpeg version\s+([0-9]+(?:\.[0-9]+)*)", RegexOptions.IgnoreCase)]
    private static partial Regex FfmpegVersionRegex();

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumericPartRegex();
}
