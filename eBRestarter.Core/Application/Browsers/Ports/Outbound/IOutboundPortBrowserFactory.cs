using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Application.Browsers.Ports.Outbound;

public interface IOutboundPortBrowserFactory
{
    IOutboundPortBrowser Create(BrowserType type);
}
