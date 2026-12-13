using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Inbound;

namespace eBRestarter.Application.Browsers.BehavioralComponents.Services;

public sealed class TabRestarterExtensionService : IInboundPortTabRestarterExtensionService
{
    private static readonly TimeSpan MaximumWaitTime = TimeSpan.FromMinutes(TabRestarterSettings.MaximumWaitMinutes);
    private static readonly TimeSpan MinimumWaitTime = TimeSpan.FromMinutes(TabRestarterSettings.MinimumWaitMinutes);

    private readonly IOutboundPortBrowserExtensionDeployment _deployment;
    private readonly IOutboundPortBrowserExtensionPathProvider _pathProvider;
    private readonly IOutboundPortTabRestarterConfigRepository _configRepository;
    private readonly IOutboundPortFileSystem _fileSystem;
    private readonly IOutboundPortOsProcessControl _processControl;
    private readonly IInboundPortSettingsStore _settingsStore;

    public TabRestarterExtensionService(
        IOutboundPortBrowserExtensionDeployment deployment,
        IOutboundPortBrowserExtensionPathProvider pathProvider,
        IOutboundPortTabRestarterConfigRepository configRepository,
        IOutboundPortFileSystem fileSystem,
        IOutboundPortOsProcessControl processControl,
        IInboundPortSettingsStore settingsStore)
    {
        _deployment = deployment;
        _pathProvider = pathProvider;
        _configRepository = configRepository;
        _fileSystem = fileSystem;
        _processControl = processControl;
        _settingsStore = settingsStore;
    }

    public void EnsureDeployed()
    {
        _deployment.EnsureExtensionIsDeployed();
    }

    public TabRestarterSettings? LoadSettings()
    {
        return _configRepository.Load();
    }

    public TabRestarterSettings SaveSettings(TabRestarterLanguage language, TimeSpan waitTime)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(waitTime, MinimumWaitTime);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(waitTime, MaximumWaitTime);

        TabRestarterSettings settings = new(language, EVisitorLinks.SurfbarFor(_settingsStore.Current.Username), waitTime);

        _configRepository.Save(settings);

        return settings;
    }

    public void OpenExtensionFolder()
    {
        string folder = _pathProvider.RetrieveExtensionFolderPath();

        if (_fileSystem.DirectoryExists(folder) is false)
        {
            _fileSystem.CreateDirectory(folder);
        }

        _processControl.OpenDirectoryInFileBrowser(folder);
    }
}
