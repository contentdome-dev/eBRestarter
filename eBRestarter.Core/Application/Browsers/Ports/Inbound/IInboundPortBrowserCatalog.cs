using eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Core.Application.Browsers.Ports.Inbound;

/// <summary>
/// The supported browsers as the UI shows them.
/// </summary>
public interface IInboundPortBrowserCatalog
{
    /// <summary>All supported browsers with installation state and version.</summary>
    Task<IReadOnlyList<BrowserInfo>> FindBrowsersAsync();

    /// <summary>Name, icon and download link of a browser (without probing installation or version).</summary>
    BrowserInfo Describe(BrowserType type);

    BrowserAddonState RetrieveAddonState(BrowserType type);

    /// <summary>Opens the add-on store page in the eBRestarter profile of the browser.</summary>
    bool OpenAddonStore(BrowserType type);

    /// <summary>Makes <paramref name="type"/> the browser the restarter cycle uses.</summary>
    void SelectBrowser(BrowserType type);
}
