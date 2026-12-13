using System.Globalization;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Browsers.ObjectArchetypes.Models;
using eBRestarter.Infrastructure.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

public sealed class AdapterVivaldiBrowserWrapper : AdapterChromiumBrowserBaseWrapper
{
    private const string DisplayVersionValueName = "DisplayVersion";
    private const string MachineUninstallRegistryKeyPattern = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{0}";
    private const string Wow64UninstallRegistryKeyPattern = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{0}";

    private static readonly ChromiumBrowserDescriptor Descriptor = new()
    {
        Type = BrowserType.Vivaldi,
        DisplayName = "Vivaldi",
        DownloadUrl = WebLinks.VivaldiDownloadLinkDE,
        ExtensionInstallUrl = WebLinks.ChromeEVisitorAddOnLink,
        IconPath = "ms-appx:///Resources/Visuals/Icons/Intersection/si_vivaldi.png",
        ProcessName = "vivaldi",
        ExeFileName = "vivaldi.exe",
        ExtensionId = "agchmcconfdfcenopioeilpgjngelefk",
        BrowserRegistryName = "Vivaldi",
        ProgramFilesSubPath = @"Vivaldi\Application",
        RegistryKeyVersion = @"Software\Vivaldi\BLBeacon",
        UninstallSubKey = "Vivaldi"
    };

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
            logger,
            Descriptor)
    {
    }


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
}
