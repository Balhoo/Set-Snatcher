using System.Text;

namespace SetSnatcher.Infrastructure.Security;

public sealed class CookieTextStore(string folderPath)
{
    public string ManagedFilePath => Path.Combine(folderPath, "cookies.txt");

    public async Task<CookieFileValidationResult> SaveAsync(
        string content,
        CancellationToken cancellationToken = default)
    {
        var validation = CookieFileValidator.ValidateContent(content);
        if (!validation.IsValid)
        {
            return validation;
        }

        Directory.CreateDirectory(folderPath);
        var temporaryPath = ManagedFilePath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            var normalized = Normalize(content);
            await File.WriteAllTextAsync(temporaryPath, normalized, new UTF8Encoding(false), cancellationToken);
            File.Move(temporaryPath, ManagedFilePath, overwrite: true);
            File.SetAttributes(ManagedFilePath, File.GetAttributes(ManagedFilePath) | FileAttributes.Hidden);
            return validation;
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public bool Owns(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && string.Equals(
            Path.GetFullPath(path),
            Path.GetFullPath(ManagedFilePath),
            StringComparison.OrdinalIgnoreCase);

    public void Delete()
    {
        if (File.Exists(ManagedFilePath))
        {
            File.SetAttributes(ManagedFilePath, FileAttributes.Normal);
            File.Delete(ManagedFilePath);
        }
    }

    private static string Normalize(string content) =>
        content.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Trim()
            .Replace("\n", Environment.NewLine, StringComparison.Ordinal)
        + Environment.NewLine;
}
