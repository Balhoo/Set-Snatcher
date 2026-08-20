using System.Text.RegularExpressions;

namespace SetSnatcher.Core.Services;

public static partial class WindowsNameSanitizer
{
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static string Sanitize(string? value, string fallback = "Sin título")
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var sanitized = InvalidCharacters().Replace(value.Replace("__", "-").Replace('_', ' '), string.Empty);
        sanitized = Whitespace().Replace(sanitized, " ").Trim().TrimEnd('.', ' ');

        if (string.IsNullOrWhiteSpace(sanitized))
        {
            return fallback;
        }

        if (ReservedNames.Contains(Path.GetFileNameWithoutExtension(sanitized)))
        {
            sanitized = $"_{sanitized}";
        }

        return sanitized.Length <= 180 ? sanitized : sanitized[..180].TrimEnd();
    }

    [GeneratedRegex("[<>:\"/\\\\|?*]")]
    private static partial Regex InvalidCharacters();

    [GeneratedRegex("\\s+")]
    private static partial Regex Whitespace();
}
