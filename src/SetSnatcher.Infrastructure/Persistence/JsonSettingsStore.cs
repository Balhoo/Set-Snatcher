using System.Text.Json;
using System.Text.Json.Serialization;
using SetSnatcher.Core.Contracts;
using SetSnatcher.Core.Models;

namespace SetSnatcher.Infrastructure.Persistence;

public sealed class JsonSettingsStore(string filePath) : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            return new AppSettings();
        }

        await using var stream = File.OpenRead(filePath);
        return (await JsonSerializer.DeserializeAsync<AppSettings>(stream, JsonOptions, cancellationToken) ?? new AppSettings()).Validate();
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        settings.Validate();
        var directory = Path.GetDirectoryName(filePath) ?? throw new InvalidOperationException("La ruta de configuración no tiene directorio.");
        Directory.CreateDirectory(directory);
        var temporaryPath = $"{filePath}.tmp";

        await using (var stream = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(stream, settings, JsonOptions, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }

        File.Move(temporaryPath, filePath, overwrite: true);
    }
}
