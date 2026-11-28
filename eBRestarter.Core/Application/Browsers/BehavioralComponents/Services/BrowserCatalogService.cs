using eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Core.Application.Browsers.Ports.Inbound;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Settings.Ports.Inbound;

namespace eBRestarter.Core.Application.Browsers.BehavioralComponents.Services;

public sealed class BrowserCatalogService(
    IOutboundPortBrowserDiscoveryProvider browserDiscovery,
    IOutboundPortBrowserFactory browserFactory,
    IInboundPortSettingsStore settingsStore) : IInboundPortBrowserCatalog
{
    private readonly IOutboundPortBrowserDiscoveryProvider _browserDiscovery = browserDiscovery;
    private readonly IOutboundPortBrowserFactory _browserFactory = browserFactory;
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;

    public async Task<IReadOnlyList<BrowserInfo>> FindBrowsersAsync()
    {
        var browsers = await _browserDiscovery.FindInstalledBrowsersAsync().ConfigureAwait(false);
        return [.. browsers];
    }

    public BrowserInfo Describe(BrowserType type)
    {
        var browser = _browserFactory.Create(type);

        return new BrowserInfo
        {
            Type = type,
            Name = browser.DisplayName,
            IconPath = browser.IconPath,
            DownloadUrl = browser.DownloadUrl,
        };
    }

    public BrowserAddonState RetrieveAddonState(BrowserType type)
    {
        var browser = _browserFactory.Create(type);
        bool isInstalled = browser.IsInstalled;

        return new BrowserAddonState(isInstalled, isInstalled && browser.IsExtensionInstalled());
    }

    public bool OpenAddonStore(BrowserType type)
    {
        var browser = _browserFactory.Create(type);

        return !string.IsNullOrWhiteSpace(browser.ExtensionInstallUrl) && browser.Start(browser.ExtensionInstallUrl);
    }

    public void SelectBrowser(BrowserType type)
    {
        _settingsStore.Update(config => config with { Browser = config.Browser with { Selected = type.ToString() } });
    }
}
