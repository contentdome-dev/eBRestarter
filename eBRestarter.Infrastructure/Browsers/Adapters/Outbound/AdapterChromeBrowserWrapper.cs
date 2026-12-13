using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

public sealed class AdapterChromeBrowserWrapper
    : AdapterChromiumBrowserBaseWrapper
{
    private const string DefaultBrowserRegistryName = "Google Chrome";
    private const string DefaultDisplayName = "Chrome";
    private const string DefaultExeFileName = "chrome.exe";
    private const string DefaultExtensionId = "agchmcconfdfcenopioeilpgjngelefk";
    private const string DefaultIconPath = "ms-appx:///Resources/Visuals/Icons/Intersection/fa_chrome.png";
    private const string DefaultProcessName = "chrome";
    private const string DefaultProgramFilesSubPath = @"Google\Chrome\Application";
    private const string DefaultRegistryKeyVersion = @"Software\Google\Chrome\BLBeacon";
    private const string DefaultUninstallSubKey = "Google Chrome";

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
            logger)
    {
    }



    protected override string BrowserRegistryName => DefaultBrowserRegistryName;
    public override string DisplayName => DefaultDisplayName;
    public override string DownloadUrl => WebLinks.ChromeDownloadLinkDE;
    protected override string ExeFileName => DefaultExeFileName;
    protected override string ExtensionId => DefaultExtensionId;
    public override string ExtensionInstallUrl => WebLinks.ChromeEVisitorAddOnLink;
    public override string IconPath => DefaultIconPath;
    protected override string ProcessName => DefaultProcessName;
    protected override string ProgramFilesSubPath => DefaultProgramFilesSubPath;
    protected override string RegistryKeyVersion => DefaultRegistryKeyVersion;
    protected override string UninstallSubKey => DefaultUninstallSubKey;

    public override BrowserType Type => BrowserType.Chrome;

}
