using System;
using System.Threading.Tasks;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Update.ObjectArchetypes.DTOs;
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
        return new CheckUpdateResponse(updateInfo.IsUpdateAvailable, updateInfo.LatestVersion);
    }

    public async Task PerformUpdateAsync()
    {
        var updateInfo = await _updateService.CheckForUpdateAsync().ConfigureAwait(false);
        
        if (!updateInfo.IsUpdateAvailable)
        {
            return;
        }

        await _updateService.DownloadAndInstallAsync(updateInfo).ConfigureAwait(false);
    }
}
