using SetSnatcher.Core.Models;

namespace SetSnatcher.Core.Contracts;

public interface IMediaDownloader
{
    Task DownloadAsync(
        DownloadRequest request,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
