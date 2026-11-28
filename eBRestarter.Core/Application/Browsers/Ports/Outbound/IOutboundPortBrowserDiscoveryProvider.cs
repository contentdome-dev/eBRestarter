using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Models;

namespace eBRestarter.Core.Application.Browsers.Ports.Outbound;

public interface IOutboundPortBrowserDiscoveryProvider
{
    Task<IEnumerable<BrowserInfo>> FindInstalledBrowsersAsync();
}

