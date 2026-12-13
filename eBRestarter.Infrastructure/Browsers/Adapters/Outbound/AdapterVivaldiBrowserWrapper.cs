using System.Globalization;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

public sealed class AdapterVivaldiBrowserWrapper
    : AdapterChromiumBrowserBaseWrapper
{
    private const string DefaultBrowserRegistryName = "Vivaldi";
    private const string DefaultDisplayName = "Vivaldi";
    private const string DefaultExeFileName = "vivaldi.exe";
    private const string DefaultExtensionId = "agchmcconfdfcenopioeilpgjngelefk";
    private const string DefaultIconPath = "ms-appx:///Resources/Visuals/Icons/Intersection/si_vivaldi.png";
    private const string DefaultProcessName = "vivaldi";
    private const string DefaultProgramFilesSubPath = @"Vivaldi\Application";
    private const string DefaultRegistryKeyVersion = @"Software\Vivaldi\BLBeacon";
    private const string DefaultUninstallSubKey = "Vivaldi";
    private const string DisplayVersionValueName = "DisplayVersion";
    private const string MachineUninstallRegistryKeyPattern = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{0}";
    private const string Wow64UninstallRegistryKeyPattern = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{0}";

    public AdapterVivaldiBrowserWrapper(
        IOutboundPortOsProcessControl processControlPort,
        IOutboundPortSystemConfigurationRepository settingsPort,
        IOutboundPortFileSystem fileSystemPort,
        IBrowserProcessService processService,
        IOutboundPortOsAppPathProvider storagePaths,
        ILogger<AdapterVivaldiBrowserWrapper> logger)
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

    public override string BrowserVersion
    {
        get
        {
            string uninstallPath = string.Format(CultureInfo.InvariantCulture, MachineUninstallRegistryKeyPattern, UninstallSubKey);
            string uninstallPathWow = string.Format(CultureInfo.InvariantCulture, Wow64UninstallRegistryKeyPattern, UninstallSubKey);

            object? versionObj = _settingsPort.GetUserValue(uninstallPath, DisplayVersionValueName);

            if (versionObj is null)
            {
                versionObj = _settingsPort.GetSystemValue(uninstallPath, DisplayVersionValueName);
            }

            if (versionObj is null)
            {
                versionObj = _settingsPort.GetSystemValue(uninstallPathWow, DisplayVersionValueName);
            }

            if (versionObj?.ToString() is { Length: > 0 } versionString)
            {
                return CleanVersionString(versionString);
            }

            return base.BrowserVersion;
        }
    }

    public override string DisplayName => DefaultDisplayName;
    public override string DownloadUrl => WebLinks.VivaldiDownloadLinkDE;
    protected override string ExeFileName => DefaultExeFileName;
    protected override string ExtensionId => DefaultExtensionId;
    public override string ExtensionInstallUrl => WebLinks.ChromeEVisitorAddOnLink;
    public override string IconPath => DefaultIconPath;
    protected override string ProcessName => DefaultProcessName;
    protected override string ProgramFilesSubPath => DefaultProgramFilesSubPath;
    protected override string RegistryKeyVersion => DefaultRegistryKeyVersion;
    protected override string UninstallSubKey => DefaultUninstallSubKey;

    public override BrowserType Type => BrowserType.Vivaldi;

}
