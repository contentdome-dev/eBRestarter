namespace eBRestarter.Core.Application.Browsers.Ports.Outbound;

public interface IOutboundPortBrowserConfigRepository
{
    void SetBrowserStartupBoost(bool enable);
    bool IsBrowserStartupBoostEnabled();
}
