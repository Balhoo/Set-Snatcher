namespace SetSnatcher.Infrastructure.Security;

public sealed record CookieFileValidationResult(bool IsValid, int CookieCount, string Message);

public static class CookieFileValidator
{
    private const long MaximumFileSize = 10 * 1024 * 1024;

    public static async Task<CookieFileValidationResult> ValidateAsync(
        string? filePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return new(false, 0, "Selecciona un archivo de cookies.");
        }

        var file = new FileInfo(filePath);
        if (!file.Exists)
        {
            return new(false, 0, "El archivo de cookies ya no existe.");
        }

        if (file.Length == 0)
        {
            return new(false, 0, "El archivo de cookies está vacío.");
        }

        if (file.Length > MaximumFileSize)
        {
            return new(false, 0, "El archivo de cookies supera el límite de 10 MB.");
        }

        var content = await File.ReadAllTextAsync(file.FullName, cancellationToken);
        return ValidateContent(content);
    }

    public static CookieFileValidationResult ValidateContent(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return new(false, 0, "El contenido de cookies está vacío.");
        }

        if (System.Text.Encoding.UTF8.GetByteCount(content) > MaximumFileSize)
        {
            return new(false, 0, "El contenido de cookies supera el límite de 10 MB.");
        }

        var cookieCount = 0;
        var hasNetscapeHeader = false;
        using var reader = new StringReader(content);
        while (reader.ReadLine() is { } line)
        {
            var value = line.Trim();
            if (value.Length == 0)
            {
                continue;
            }

            if (value.StartsWith("# Netscape HTTP Cookie File", StringComparison.OrdinalIgnoreCase)
                || value.StartsWith("# HTTP Cookie File", StringComparison.OrdinalIgnoreCase))
            {
                hasNetscapeHeader = true;
                continue;
            }

            var cookieLine = value.StartsWith("#HttpOnly_", StringComparison.OrdinalIgnoreCase)
                ? value[1..]
                : value;
            if (cookieLine.StartsWith('#'))
            {
                continue;
            }

            var fields = cookieLine.Split('\t');
            if (fields.Length >= 7
                && !string.IsNullOrWhiteSpace(fields[0])
                && !string.IsNullOrWhiteSpace(fields[5]))
            {
                cookieCount++;
            }
        }

        if (!hasNetscapeHeader && cookieCount == 0)
        {
            return new(false, 0, "El archivo no usa el formato Netscape compatible con yt-dlp.");
        }

        if (cookieCount == 0)
        {
            return new(false, 0, "El archivo no contiene cookies válidas.");
        }

        return new(true, cookieCount, $"Archivo válido · {cookieCount} cookies detectadas");
    }
}
