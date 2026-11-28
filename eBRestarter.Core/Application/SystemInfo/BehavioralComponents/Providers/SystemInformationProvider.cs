using System;
using System.Threading.Tasks;
using eBRestarter.Core.Application.SystemInfo.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Core.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.Core.Application.SystemInfo.BehavioralComponents.Providers;

public sealed class SystemInformationProvider(
    IOutboundPortHardwareInfoProvider hardwareInfoProvider,
    IOutboundPortOsEditionProvider osEditionProvider,
    IOutboundPortSystemInfoProvider systemInfoProvider) : IInboundPortSystemInformationProvider
{
    private readonly IOutboundPortHardwareInfoProvider _hardwareInfoProvider = hardwareInfoProvider;
    private readonly IOutboundPortOsEditionProvider _osEditionProvider = osEditionProvider;
    private readonly IOutboundPortSystemInfoProvider _systemInfoProvider = systemInfoProvider;

    public async Task<SystemInformationResponse> RetrieveAsync()
    {
        var hardwareTask = _hardwareInfoProvider.RetrieveHardwareInfoAsync();
        var editionTask = _osEditionProvider.RetrieveOsEditionAsync();

        await Task.WhenAll(hardwareTask, editionTask).ConfigureAwait(false);

        var hardware = await hardwareTask.ConfigureAwait(false);
        var edition = await editionTask.ConfigureAwait(false);

        var osDisplayVersion = _systemInfoProvider.RetrieveCurrentOsDisplayVersion();
        var osBuildVersion = _systemInfoProvider.RetrieveCurrentOsBuildVersion();
        var browserName = _systemInfoProvider.RetrieveCurrentStandardBrowserName();

        return new SystemInformationResponse(
            ProcessorName: hardware.ProcessorName,
            GraphicsCardName: hardware.GraphicsCardName,
            InstalledRam: hardware.InstalledRam,
            OsEdition: edition,
            OsDisplayVersion: osDisplayVersion,
            OsBuildVersion: osBuildVersion,
            StandardBrowserName: browserName);
    }
}