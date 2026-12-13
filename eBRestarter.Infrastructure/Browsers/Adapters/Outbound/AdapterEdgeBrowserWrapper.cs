using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;
using eBRestarter.Infrastructure.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound;

public sealed class AdapterEdgeBrowserWrapper
    : AdapterChromiumBrowserBaseWrapper
{
    private const string DefaultBrowserRegistryName = "Microsoft Edge";
    private const string DefaultDisplayName = "Edge";
    private const string DefaultExeFileName = "msedge.exe";
    private const string DefaultExtensionId = "kjhejmaladginnedpoppohfnkionnghi";
    private const string DefaultIconPath = "ms-appx:///Resources/Visuals/Icons/Intersection/fa_edge.png";
    private const string DefaultProcessName = "msedge";
    private const string DefaultProgramFilesSubPath = @"Microsoft\Edge\Application";
    private const string DefaultRegistryKeyVersion = @"Software\Microsoft\Edge\BLBeacon";
    private const string DefaultUninstallSubKey = "Microsoft Edge";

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
            logger)
    {
    }



    protected override string BrowserRegistryName => DefaultBrowserRegistryName;
    public override string DisplayName => DefaultDisplayName;
    public override string DownloadUrl => WebLinks.EdgeDownloadLinkDE;
    protected override string ExeFileName => DefaultExeFileName;
    protected override string ExtensionId => DefaultExtensionId;
    public override string ExtensionInstallUrl => WebLinks.EdgeEVisitorAddOnLink;
    public override string IconPath => DefaultIconPath;
    protected override string ProcessName => DefaultProcessName;
    protected override string ProgramFilesSubPath => DefaultProgramFilesSubPath;
    protected override string RegistryKeyVersion => DefaultRegistryKeyVersion;
    protected override string UninstallSubKey => DefaultUninstallSubKey;

    public override BrowserType Type => BrowserType.Edge;

}
