namespace SetSnatcher.Core.Models;

public enum AudioFormat
{
    Wav,
    Aiff,
    Flac,
    Mp3,
    AacM4a
}

public static class AudioFormatExtensions
{
    public static string DisplayName(this AudioFormat format) => format switch
    {
        AudioFormat.Wav => "WAV",
        AudioFormat.Aiff => "AIFF",
        AudioFormat.Flac => "FLAC",
        AudioFormat.Mp3 => "MP3 (320 kbps)",
        AudioFormat.AacM4a => "AAC/M4A",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };

    public static string Extension(this AudioFormat format) => format switch
    {
        AudioFormat.Wav => ".wav",
        AudioFormat.Aiff => ".aiff",
        AudioFormat.Flac => ".flac",
        AudioFormat.Mp3 => ".mp3",
        AudioFormat.AacM4a => ".m4a",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };
}
