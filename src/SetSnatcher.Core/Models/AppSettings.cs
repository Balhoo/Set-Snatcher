namespace SetSnatcher.Core.Models;

public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 1;
    public const int DownloadConcurrency = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public AudioFormat Format { get; init; } = AudioFormat.Wav;
    public string DestinationFolder { get; init; } = string.Empty;
    public int DelaySeconds { get; init; } = 15;
    public bool CreateSessionFolder { get; init; } = true;
    public bool EmbedMetadata { get; init; } = true;
    public bool EmbedArtwork { get; init; } = true;
    public bool NormalizeVolume { get; init; }
    public bool KeepOriginal { get; init; }
    public string SearchSource { get; init; } = "YouTube Music";
    public string? CookiesPath { get; init; }

    public AppSettings Validate()
    {
        if (SchemaVersion is < 1 or > CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Versión de configuración no compatible: {SchemaVersion}.");
        }

        if (DelaySeconds is < 0 or > 600)
        {
            throw new InvalidDataException("La demora debe estar entre 0 y 600 segundos.");
        }

        return this;
    }
}
