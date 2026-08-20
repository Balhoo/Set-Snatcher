using SetSnatcher.Core.Models;

namespace SetSnatcher.Core.Contracts;

public interface ICsvImportParser
{
    Task<CsvImportResult> ParseAsync(string filePath, CancellationToken cancellationToken = default);
}
