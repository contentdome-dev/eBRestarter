using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;
using eBRestarter.Infrastructure.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

public sealed class AdapterBraveBrowserWrapper : AdapterChromiumBrowserBaseWrapper
{
    private static readonly ChromiumBrowserDescriptor Descriptor = new()
    {
        Type = BrowserType.Brave,
        DisplayName = "Brave",
        DownloadUrl = WebLinks.BraveDownloadLinkDE,
        ExtensionInstallUrl = "https://chrome.google.com/webstore/detail/ebesucher-addon/agchmcconfdfcenopioeilpgjngelefk",
        IconPath = "ms-appx:///Resources/Visuals/Icons/Intersection/fa_brave.png",
        ProcessName = "brave",
        ExeFileName = "brave.exe",
        ExtensionId = "agchmcconfdfcenopioeilpgjngelefk",
        BrowserRegistryName = "Brave",
        ProgramFilesSubPath = @"BraveSoftware\Brave-Browser\Application",
        RegistryKeyVersion = @"Software\BraveSoftware\Brave-Browser\BLBeacon",
        UninstallSubKey = "BraveSoftware Brave-Browser"
    };

    public AdapterBraveBrowserWrapper(
        IOutboundPortOsProcessControl processControlPort,
        IOutboundPortSystemConfigurationRepository settingsPort,
        IOutboundPortFileSystem fileSystemPort,
        IBrowserProcessService processService,
        IOutboundPortOsAppPathProvider storagePaths,
        ILogger<AdapterBraveBrowserWrapper> logger)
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
