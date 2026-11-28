using eBRestarter.Core.Application.Platform.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortHttpDownload
{
    Task DownloadFileAsync(
        string url,
        string destinationPath,
        IProgress<DownloadProgressStatus> progress,
        CancellationToken cancel);
}
