using eBRestarter.Application.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Application.Browsers.Ports.Outbound;

public interface IOutboundPortBrowserDiscoveryProvider
{
    Task<IEnumerable<BrowserInfo>> FindInstalledBrowsersAsync();
}

