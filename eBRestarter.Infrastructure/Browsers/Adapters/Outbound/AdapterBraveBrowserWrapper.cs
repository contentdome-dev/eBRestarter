using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

public sealed class AdapterBraveBrowserWrapper : AdapterChromiumBrowserBaseWrapper
{
    private const string ChromeWebStoreExtensionBaseUrl = "https://chrome.google.com/webstore/detail/ebesucher-addon/";
    private const string DefaultBrowserRegistryName = "Brave";
    private const string DefaultDisplayName = "Brave";
    private const string DefaultExeFileName = "brave.exe";
    private const string DefaultExtensionId = "agchmcconfdfcenopioeilpgjngelefk";
    private const string DefaultIconPath = "ms-appx:///Resources/Visuals/Icons/Intersection/fa_brave.png";
    private const string DefaultProcessName = "brave";
    private const string DefaultProgramFilesSubPath = @"BraveSoftware\Brave-Browser\Application";
    private const string DefaultRegistryKeyVersion = @"Software\BraveSoftware\Brave-Browser\BLBeacon";
    private const string DefaultUninstallSubKey = "BraveSoftware Brave-Browser";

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
            logger)
    {
    }



    protected override string BrowserRegistryName => DefaultBrowserRegistryName;
    public override string DisplayName => DefaultDisplayName;
    public override string DownloadUrl => WebLinks.BraveDownloadLinkDE;
    protected override string ExeFileName => DefaultExeFileName;
    protected override string ExtensionId => DefaultExtensionId;
    public override string ExtensionInstallUrl => $"{ChromeWebStoreExtensionBaseUrl}{ExtensionId}";
    public override string IconPath => DefaultIconPath;
    protected override string ProcessName => DefaultProcessName;
    protected override string ProgramFilesSubPath => DefaultProgramFilesSubPath;
    protected override string RegistryKeyVersion => DefaultRegistryKeyVersion;
    protected override string UninstallSubKey => DefaultUninstallSubKey;

    public override BrowserType Type => BrowserType.Brave;

}
