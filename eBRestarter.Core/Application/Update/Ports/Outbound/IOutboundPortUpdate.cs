using eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Update.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Update.Ports.Outbound;

public interface IOutboundPortUpdate
{
    Task<UpdateInfo> CheckForUpdateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the setup of <paramref name="updateInfo"/>, checks its signature, runs it and exits the app when
    /// Setup succeeds.
    /// </summary>
    /// <returns>
    /// <see cref="UpdateInstallOutcome.Installed"/>, <see cref="UpdateInstallOutcome.DownloadRejected"/> or
    /// <see cref="UpdateInstallOutcome.InstallerNotCompleted"/>.
    /// </returns>
    Task<UpdateInstallOutcome> DownloadAndInstallAsync(UpdateInfo updateInfo, CancellationToken cancellationToken = default);
}
