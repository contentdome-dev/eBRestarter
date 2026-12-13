using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.ObjectArchetypes.Models;
using eBRestarter.Application.Browsers.Ports.Inbound;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.Browsers.BehavioralComponents.Services;

public sealed class BrowserCatalogService : IInboundPortBrowserCatalog
{
    private readonly IOutboundPortBrowserDiscoveryProvider _browserDiscovery;
    private readonly IOutboundPortBrowserFactory _browserFactory;
    private readonly IInboundPortSettingsStore _settingsStore;

    public BrowserCatalogService(
        IOutboundPortBrowserDiscoveryProvider browserDiscovery,
        IOutboundPortBrowserFactory browserFactory,
        IInboundPortSettingsStore settingsStore)
    {
        _browserDiscovery = browserDiscovery;
        _browserFactory = browserFactory;
        _settingsStore = settingsStore;
    }

    public async Task<IReadOnlyList<BrowserInfo>> FindBrowsersAsync()
    {
        IEnumerable<BrowserInfo> browsers = await _browserDiscovery.FindInstalledBrowsersAsync().ConfigureAwait(false);

        return [.. browsers];
    }

    public BrowserInfo Describe(BrowserType type)
    {
        IOutboundPortBrowser browser = _browserFactory.Create(type);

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
        IOutboundPortBrowser browser = _browserFactory.Create(type);

        bool isInstalled = browser.IsInstalled;

        return new BrowserAddonState(isInstalled, isInstalled && browser.IsExtensionInstalled());
    }

    public bool OpenAddonStore(BrowserType type)
    {
        IOutboundPortBrowser browser = _browserFactory.Create(type);

        return !string.IsNullOrWhiteSpace(browser.ExtensionInstallUrl) && browser.Start(browser.ExtensionInstallUrl);
    }

    public void SelectBrowser(BrowserType type)
    {
        _settingsStore.Update(config =>
        {
            BrowserSettings updatedBrowser = config.Browser with
            {
                Selected = type.ToString()
            };

            return config with
            {
                Browser = updatedBrowser
            };
        });
    }
}
