using eBRestarter.Core.Application.Platform.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.Platform.Ports.Outbound;

public interface IOutboundPortHttpDownload
{
    /// <param name="url">An https address.</param>
    /// <param name="destinationPath">The file to write.</param>
    /// <param name="progress">Receives the progress.</param>
    /// <param name="cancel">Cancels the download.</param>
    /// <param name="isAllowedSource">
    /// Checks the address the download comes from after all redirects; <see langword="null"/> allows every https address.
    /// </param>
    /// <exception cref="TimeoutException">The server sent no data for too long.</exception>
    Task DownloadFileAsync(
        string url,
        string destinationPath,
        IProgress<DownloadProgressStatus> progress,
        CancellationToken cancel,
        Func<Uri, bool>? isAllowedSource = null);
}
