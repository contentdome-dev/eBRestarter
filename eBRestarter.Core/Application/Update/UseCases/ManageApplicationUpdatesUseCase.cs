using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Update.ObjectArchetypes.DTOs;
using eBRestarter.Application.Update.ObjectArchetypes.Enums;
using eBRestarter.Application.Update.Ports.Outbound;

namespace eBRestarter.Application.Update.UseCases;

public sealed class ManageApplicationUpdatesUseCase
{
    private readonly IOutboundPortUpdate _updateService;
    private readonly IOutboundPortAppVersionInfoProvider _appVersionProvider;

    public ManageApplicationUpdatesUseCase(
        IOutboundPortUpdate updateService,
        IOutboundPortAppVersionInfoProvider appVersionProvider)
    {
        _updateService = updateService;
        _appVersionProvider = appVersionProvider;
    }

    public string CurrentVersion
    {
        get { return _appVersionProvider.RetrieveAppVersion(); }
    }

    public async Task<CheckUpdateResponse> CheckForUpdatesAsync()
    {
        UpdateInfo updateInfo = await _updateService.CheckForUpdateAsync().ConfigureAwait(false);

        return new CheckUpdateResponse(updateInfo.IsUpdateAvailable, updateInfo.LatestVersion, updateInfo.CheckFailed);
    }

    /// <summary>Checks again and installs the latest release if it is newer.</summary>
    public async Task<UpdateInstallOutcome> PerformUpdateAsync()
    {
        UpdateInfo updateInfo = await _updateService.CheckForUpdateAsync().ConfigureAwait(false);

        if (updateInfo.CheckFailed)
        {
            return UpdateInstallOutcome.CheckFailed;
        }

        if (updateInfo.IsUpdateAvailable is false)
        {
            return UpdateInstallOutcome.NoUpdateAvailable;
        }

        return await _updateService.DownloadAndInstallAsync(updateInfo).ConfigureAwait(false);
    }
}
