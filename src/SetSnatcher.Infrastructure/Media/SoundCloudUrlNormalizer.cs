namespace SetSnatcher.Infrastructure.Media;

public static class SoundCloudUrlNormalizer
{
    private static readonly HttpClient RedirectClient = new(new HttpClientHandler
    {
        AllowAutoRedirect = true,
        MaxAutomaticRedirections = 8
    })
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    public static bool IsSoundCloudUri(Uri? uri) => uri is not null
        && (uri.Host.EndsWith("soundcloud.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("on.soundcloud.com", StringComparison.OrdinalIgnoreCase));

    public static async Task<string> NormalizeAsync(string input, CancellationToken cancellationToken = default)
    {
        var trimmed = input.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || !IsSoundCloudUri(uri))
        {
            return trimmed;
        }

        if (uri.Host.Equals("on.soundcloud.com", StringComparison.OrdinalIgnoreCase))
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await RedirectClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            response.EnsureSuccessStatusCode();
            uri = response.RequestMessage?.RequestUri
                ?? throw new InvalidOperationException("SoundCloud no devolvió el destino del enlace corto.");
            if (!IsSoundCloudUri(uri))
            {
                throw new InvalidOperationException("El enlace corto no dirige a una página válida de SoundCloud.");
            }
        }

        return RemoveTrackingParameters(uri).AbsoluteUri;
    }

    public static string NormalizeKnownUrl(string input)
    {
        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var uri) || !IsSoundCloudUri(uri))
        {
            return input.Trim();
        }
        return RemoveTrackingParameters(uri).AbsoluteUri;
    }

    private static Uri RemoveTrackingParameters(Uri uri)
    {
        var builder = new UriBuilder(uri)
        {
            Host = uri.Host is "www.soundcloud.com" or "m.soundcloud.com" ? "soundcloud.com" : uri.Host,
            Fragment = string.Empty
        };
        var kept = uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(pair =>
            {
                var name = Uri.UnescapeDataString(pair.Split('=', 2)[0]);
                return !name.Equals("si", StringComparison.OrdinalIgnoreCase)
                    && !name.StartsWith("utm_", StringComparison.OrdinalIgnoreCase);
            });
        builder.Query = string.Join('&', kept);
        return builder.Uri;
    }
}
