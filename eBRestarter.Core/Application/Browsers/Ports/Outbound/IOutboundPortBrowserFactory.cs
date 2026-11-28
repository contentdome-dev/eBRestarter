using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Browsers.Ports.Outbound;

public interface IOutboundPortBrowserFactory
{
    IOutboundPortBrowser Create(BrowserType type);
}
