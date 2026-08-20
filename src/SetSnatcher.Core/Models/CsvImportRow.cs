namespace SetSnatcher.Core.Models;

public sealed record CsvImportRow(
    int RowNumber,
    string? Artist,
    string? Title,
    string? Url,
    bool IsValid,
    string StatusMessage,
    string? Album = null,
    string? Isrc = null,
    TimeSpan? Duration = null,
    string? SpotifyUri = null,
    bool IsExportify = false);

public sealed record CsvImportResult(
    IReadOnlyList<CsvImportRow> Rows,
    string? SourceName = null,
    bool IsExportify = false)
{
    public int ValidCount => Rows.Count(row => row.IsValid);
    public int ReviewCount => Rows.Count - ValidCount;
}
