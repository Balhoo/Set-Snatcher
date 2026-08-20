using System.Text;
using SetSnatcher.Core.Contracts;
using SetSnatcher.Core.Models;

namespace SetSnatcher.Infrastructure.Csv;

public sealed class CsvImportParser : ICsvImportParser
{
    private static readonly string[] ArtistAliases = ["artist", "artist name", "artist name(s)", "artists", "artistname"];
    private static readonly string[] TitleAliases = ["track name", "track_name", "title", "track"];
    private static readonly string[] UrlAliases = ["url", "track url", "webpage_url"];
    private static readonly string[] SpotifyUriAliases = ["track uri", "spotify track uri", "spotify track url", "uri"];
    private static readonly string[] AlbumAliases = ["album name", "album", "album_name"];
    private static readonly string[] IsrcAliases = ["isrc", "track isrc"];
    private static readonly string[] DurationAliases = ["track duration (ms)", "duration_ms", "track duration", "duration"];

    public async Task<CsvImportResult> ParseAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("No se encontró el archivo CSV.", filePath);
        }

        var lines = await File.ReadAllLinesAsync(filePath, Encoding.UTF8, cancellationToken);
        if (lines.Length < 2)
        {
            throw new InvalidDataException("El CSV está vacío o no contiene filas de datos.");
        }

        var headers = ParseLine(lines[0]);
        var artistIndex = FindIndex(headers, ArtistAliases);
        var titleIndex = FindIndex(headers, TitleAliases);
        var urlIndex = FindIndex(headers, UrlAliases);
        var spotifyUriIndex = FindIndex(headers, SpotifyUriAliases);
        var albumIndex = FindIndex(headers, AlbumAliases);
        var isrcIndex = FindIndex(headers, IsrcAliases);
        var durationIndex = FindIndex(headers, DurationAliases);
        var isExportify = headers.Any(header =>
            string.Equals(header.Trim().TrimStart('\uFEFF'), "Track URI", StringComparison.OrdinalIgnoreCase))
            && titleIndex >= 0;

        if (titleIndex < 0)
        {
            throw new InvalidDataException("No se encontró una columna de título compatible.");
        }

        var rows = new List<CsvImportRow>();
        for (var lineIndex = 1; lineIndex < lines.Length; lineIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(lines[lineIndex]))
            {
                continue;
            }

            var fields = ParseLine(lines[lineIndex]);
            var artist = Read(fields, artistIndex);
            var title = Read(fields, titleIndex);
            var url = Read(fields, urlIndex);
            var spotifyUri = Read(fields, spotifyUriIndex);
            if (IsSpotifyReference(url))
            {
                spotifyUri ??= url;
                url = null;
            }
            var album = Read(fields, albumIndex);
            var isrc = Read(fields, isrcIndex);
            var duration = ParseDuration(Read(fields, durationIndex));
            var valid = !string.IsNullOrWhiteSpace(title) && (!string.IsNullOrWhiteSpace(artist) || IsDownloadableUrl(url));
            var status = valid
                ? string.IsNullOrWhiteSpace(url)
                    ? isExportify ? "Exportify · lista para resolver" : "Se buscará por artista y título"
                    : "URL descargable"
                : "Falta título y artista o URL";

            rows.Add(new(
                lineIndex + 1,
                artist,
                title,
                url,
                valid,
                status,
                album,
                isrc,
                duration,
                spotifyUri,
                isExportify));
        }

        return new(rows, Path.GetFileNameWithoutExtension(filePath), isExportify);
    }

    internal static IReadOnlyList<string> ParseLine(string line)
    {
        var values = new List<string>();
        var current = new StringBuilder();
        var quoted = false;

        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (character == '"')
            {
                if (quoted && index + 1 < line.Length && line[index + 1] == '"')
                {
                    current.Append('"');
                    index++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (character == ',' && !quoted)
            {
                values.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(character);
            }
        }

        if (quoted)
        {
            throw new InvalidDataException("El CSV contiene una comilla sin cerrar.");
        }

        values.Add(current.ToString().Trim());
        return values;
    }

    private static int FindIndex(IReadOnlyList<string> headers, IEnumerable<string> aliases)
    {
        for (var index = 0; index < headers.Count; index++)
        {
            if (aliases.Contains(headers[index].Trim().TrimStart('\uFEFF'), StringComparer.OrdinalIgnoreCase))
            {
                return index;
            }
        }
        return -1;
    }

    private static string? Read(IReadOnlyList<string> fields, int index) =>
        index >= 0 && index < fields.Count && !string.IsNullOrWhiteSpace(fields[index]) ? fields[index] : null;

    private static bool IsSpotifyReference(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && (value.StartsWith("spotify:", StringComparison.OrdinalIgnoreCase)
            || Uri.TryCreate(value, UriKind.Absolute, out var uri)
                && uri.Host.EndsWith("spotify.com", StringComparison.OrdinalIgnoreCase));

    private static bool IsDownloadableUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !uri.Host.EndsWith("spotify.com", StringComparison.OrdinalIgnoreCase);

    private static TimeSpan? ParseDuration(string? value)
    {
        if (long.TryParse(value, out var milliseconds) && milliseconds > 0)
        {
            return TimeSpan.FromMilliseconds(milliseconds);
        }

        return TimeSpan.TryParse(value, out var duration) ? duration : null;
    }
}
