using System;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Gecko;

namespace eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Factory;

public sealed class AdapterBrowserFactory : IOutboundPortBrowserFactory
{

    private const string UnsupportedBrowserErrorMessagePattern = "Browser '{0}' is not supported by {1}.";


    private readonly IServiceProvider _serviceProvider;


    public AdapterBrowserFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }


    public IOutboundPortBrowser Create(BrowserType type)
    {
        IOutboundPortBrowser? keyedBrowser = _serviceProvider.GetKeyedService<IOutboundPortBrowser>(type);

        if (keyedBrowser is not null)
        {
            return keyedBrowser;
        }

        return type switch
        {
            BrowserType.Chrome => _serviceProvider.GetRequiredService<AdapterChromeBrowserWrapper>(),
            BrowserType.Firefox => _serviceProvider.GetRequiredService<AdapterFirefoxBrowserWrapper>(),
            BrowserType.Edge => _serviceProvider.GetRequiredService<AdapterEdgeBrowserWrapper>(),
            BrowserType.Brave => _serviceProvider.GetRequiredService<AdapterBraveBrowserWrapper>(),
            BrowserType.Vivaldi => _serviceProvider.GetRequiredService<AdapterVivaldiBrowserWrapper>(),
            _ => throw new NotSupportedException(string.Format(CultureInfo.InvariantCulture, UnsupportedBrowserErrorMessagePattern, type, nameof(AdapterBrowserFactory)))
        };
    }
}

