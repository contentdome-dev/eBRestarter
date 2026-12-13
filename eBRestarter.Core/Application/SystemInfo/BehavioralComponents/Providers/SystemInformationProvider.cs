using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;
using eBRestarter.Application.SystemInfo.Ports.Inbound;
using eBRestarter.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.Application.SystemInfo.BehavioralComponents.Providers;

public sealed class SystemInformationProvider : IInboundPortSystemInformationProvider
{
    private readonly IOutboundPortHardwareInfoProvider _hardwareInfoProvider;
    private readonly IOutboundPortOsEditionProvider _osEditionProvider;
    private readonly IOutboundPortSystemInfoProvider _systemInfoProvider;

    public SystemInformationProvider(
        IOutboundPortHardwareInfoProvider hardwareInfoProvider,
        IOutboundPortOsEditionProvider osEditionProvider,
        IOutboundPortSystemInfoProvider systemInfoProvider)
    {
        _hardwareInfoProvider = hardwareInfoProvider;
        _osEditionProvider = osEditionProvider;
        _systemInfoProvider = systemInfoProvider;
    }

    public async Task<SystemInformationResponse> RetrieveAsync()
    {
        Task<HardwareInfo> hardwareTask = _hardwareInfoProvider.RetrieveHardwareInfoAsync();

        Task<string> editionTask = _osEditionProvider.RetrieveOsEditionAsync();

        await Task.WhenAll(hardwareTask, editionTask).ConfigureAwait(false);

        HardwareInfo hardware = await hardwareTask.ConfigureAwait(false);

        string edition = await editionTask.ConfigureAwait(false);

        string osDisplayVersion = _systemInfoProvider.RetrieveCurrentOsDisplayVersion();
        string osBuildVersion = _systemInfoProvider.RetrieveCurrentOsBuildVersion();
        string browserName = _systemInfoProvider.RetrieveCurrentStandardBrowserName();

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