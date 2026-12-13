using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;
using eBRestarter.Infrastructure.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

public sealed class AdapterChromeBrowserWrapper : AdapterChromiumBrowserBaseWrapper
{
    private static readonly ChromiumBrowserDescriptor Descriptor = new()
    {
        Type = BrowserType.Chrome,
        DisplayName = "Chrome",
        DownloadUrl = WebLinks.ChromeDownloadLinkDE,
        ExtensionInstallUrl = WebLinks.ChromeEVisitorAddOnLink,
        IconPath = "ms-appx:///Resources/Visuals/Icons/Intersection/fa_chrome.png",
        ProcessName = "chrome",
        ExeFileName = "chrome.exe",
        ExtensionId = "agchmcconfdfcenopioeilpgjngelefk",
        BrowserRegistryName = "Google Chrome",
        ProgramFilesSubPath = @"Google\Chrome\Application",
        RegistryKeyVersion = @"Software\Google\Chrome\BLBeacon",
        UninstallSubKey = "Google Chrome"
    };

    public AdapterChromeBrowserWrapper(
        IOutboundPortOsProcessControl processControlPort,
        IOutboundPortSystemConfigurationRepository settingsPort,
        IOutboundPortFileSystem fileSystemPort,
        IBrowserProcessService processService,
        IOutboundPortOsAppPathProvider storagePaths,
        ILogger<AdapterChromeBrowserWrapper> logger)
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
