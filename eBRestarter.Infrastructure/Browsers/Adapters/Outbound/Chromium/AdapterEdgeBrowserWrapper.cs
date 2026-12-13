using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;
using eBRestarter.Infrastructure.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

public sealed class AdapterEdgeBrowserWrapper : AdapterChromiumBrowserBaseWrapper
{
    private static readonly ChromiumBrowserDescriptor Descriptor = new()
    {
        Type = BrowserType.Edge,
        DisplayName = "Edge",
        DownloadUrl = WebLinks.EdgeDownloadLinkDE,
        ExtensionInstallUrl = WebLinks.EdgeEVisitorAddOnLink,
        IconPath = "ms-appx:///Resources/Visuals/Icons/Intersection/fa_edge.png",
        ProcessName = "msedge",
        ExeFileName = "msedge.exe",
        ExtensionId = "kjhejmaladginnedpoppohfnkionnghi",
        BrowserRegistryName = "Microsoft Edge",
        ProgramFilesSubPath = @"Microsoft\Edge\Application",
        RegistryKeyVersion = @"Software\Microsoft\Edge\BLBeacon",
        UninstallSubKey = "Microsoft Edge"
    };

    public AdapterEdgeBrowserWrapper(
        IOutboundPortOsProcessControl processControlPort,
        IOutboundPortSystemConfigurationRepository settingsPort,
        IOutboundPortFileSystem fileSystemPort,
        IBrowserProcessService processService,
        IOutboundPortOsAppPathProvider storagePaths,
        ILogger<AdapterEdgeBrowserWrapper> logger)
        : base(
            processControlPort,
            settingsPort,
            fileSystemPort,
            processService,
            storagePaths,
            logger,
            Descriptor)
    {
    }
}
