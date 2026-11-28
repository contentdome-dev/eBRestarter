using eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.Update.Ports.Outbound;

public interface IOutboundPortUpdate
{
    Task<UpdateInfo> CheckForUpdateAsync(CancellationToken cancellationToken = default);

    Task DownloadAndInstallAsync(UpdateInfo updateInfo, CancellationToken cancellationToken = default);
}