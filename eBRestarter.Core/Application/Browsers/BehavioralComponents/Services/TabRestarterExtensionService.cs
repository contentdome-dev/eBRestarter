using eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.Ports.Inbound;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Core.Application.Settings.Ports.Inbound;

namespace eBRestarter.Core.Application.Browsers.BehavioralComponents.Services;

public sealed class TabRestarterExtensionService(
    IOutboundPortBrowserExtensionDeployment deployment,
    IOutboundPortBrowserExtensionPathProvider pathProvider,
    IOutboundPortTabRestarterConfigRepository configRepository,
    IOutboundPortFileSystem fileSystem,
    IOutboundPortOsProcessControl processControl,
    IInboundPortSettingsStore settingsStore) : IInboundPortTabRestarterExtensionService
{
    private static readonly TimeSpan MaximumWaitTime = TimeSpan.FromMinutes(TabRestarterSettings.MaximumWaitMinutes);
    private static readonly TimeSpan MinimumWaitTime = TimeSpan.FromMinutes(TabRestarterSettings.MinimumWaitMinutes);

    private readonly IOutboundPortBrowserExtensionDeployment _deployment = deployment;
    private readonly IOutboundPortBrowserExtensionPathProvider _pathProvider = pathProvider;
    private readonly IOutboundPortTabRestarterConfigRepository _configRepository = configRepository;
    private readonly IOutboundPortFileSystem _fileSystem = fileSystem;
    private readonly IOutboundPortOsProcessControl _processControl = processControl;
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;

    public void EnsureDeployed() => _deployment.EnsureExtensionIsDeployed();

    public TabRestarterSettings? LoadSettings() => _configRepository.Load();

    public TabRestarterSettings SaveSettings(TabRestarterLanguage language, TimeSpan waitTime)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(waitTime, MinimumWaitTime);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(waitTime, MaximumWaitTime);

        var settings = new TabRestarterSettings(language, EVisitorLinks.SurfbarFor(_settingsStore.Current.Username), waitTime);
        _configRepository.Save(settings);
        return settings;
    }

    public void OpenExtensionFolder()
    {
        string folder = _pathProvider.RetrieveExtensionFolderPath();

        if (!_fileSystem.DirectoryExists(folder))
        {
            _fileSystem.CreateDirectory(folder);
        }

        _processControl.OpenDirectoryInFileBrowser(folder);
    }
}
