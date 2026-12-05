using System;
using System.Threading.Tasks;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Update.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Update.Ports.Outbound;

namespace eBRestarter.Core.Application.Update.UseCases;

public sealed class ManageApplicationUpdatesUseCase(
    IOutboundPortUpdate updateService,
    IOutboundPortAppVersionInfoProvider appVersionProvider)
{
    private readonly IOutboundPortUpdate _updateService = updateService;
    private readonly IOutboundPortAppVersionInfoProvider _appVersionProvider = appVersionProvider;

    public string CurrentVersion => _appVersionProvider.RetrieveAppVersion();

    public async Task<CheckUpdateResponse> CheckForUpdatesAsync()
    {
        var updateInfo = await _updateService.CheckForUpdateAsync().ConfigureAwait(false);
        return new CheckUpdateResponse(updateInfo.IsUpdateAvailable, updateInfo.LatestVersion, updateInfo.CheckFailed);
    }

    /// <summary>Checks again and installs the latest release if it is newer.</summary>
    public async Task<UpdateInstallOutcome> PerformUpdateAsync()
    {
        var updateInfo = await _updateService.CheckForUpdateAsync().ConfigureAwait(false);

        if (updateInfo.CheckFailed)
        {
            return UpdateInstallOutcome.CheckFailed;
        }

        if (!updateInfo.IsUpdateAvailable)
        {
            return UpdateInstallOutcome.NoUpdateAvailable;
        }

        return await _updateService.DownloadAndInstallAsync(updateInfo).ConfigureAwait(false);
    }
}
