using SetSnatcher.Core.Models;

namespace SetSnatcher.Core.Contracts;

public interface IMediaAnalyzer
{
    Task<IReadOnlyList<TrackItem>> AnalyzeAsync(string input, AudioFormat format, CancellationToken cancellationToken = default);
}
