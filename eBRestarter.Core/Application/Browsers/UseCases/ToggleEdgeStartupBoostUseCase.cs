using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.BehavioralComponents.Extensions;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.Application.Browsers.UseCases;

public sealed class ToggleEdgeStartupBoostUseCase
{
    private readonly IOutboundPortSystemInfoProvider _osInfoProvider;
    private readonly IOutboundPortBrowserFactory _browserFactory;
    private readonly ILogger<ToggleEdgeStartupBoostUseCase> _logger;
    private readonly IOutboundPortBrowserConfigRepository _startupService;

    public ToggleEdgeStartupBoostUseCase(
        IOutboundPortBrowserFactory browserFactory,
        ILogger<ToggleEdgeStartupBoostUseCase> logger,
        IOutboundPortBrowserConfigRepository startupService,
        IOutboundPortSystemInfoProvider osInfoProvider)
    {
        _browserFactory = browserFactory;
        _logger = logger;
        _startupService = startupService;
        _osInfoProvider = osInfoProvider;
    }

    public bool IsEnabled()
    {
        return _startupService.IsBrowserStartupBoostEnabled();
    }

    public bool IsEdgeInstalled()
    {
        IOutboundPortBrowser edgeBrowser = _browserFactory.Create(BrowserType.Edge);

        return edgeBrowser.IsInstalled;
    }

    /// <summary>Changing the setting writes to HKLM and therefore requires administrator rights.</summary>
    public bool IsUserAdministrator()
    {
        return _osInfoProvider.IsUserAdministrator();
    }

    public ToggleEdgeStartupBoostResponse Toggle(bool shouldEnable)
    {
        try
        {
            _startupService.SetBrowserStartupBoost(shouldEnable);
            return new ToggleEdgeStartupBoostResponse(true, shouldEnable);
        }
        catch (Exception exception)
        {
            _logger.LogToggleStartupBoostFailed(exception, shouldEnable);

            bool previousState = shouldEnable is false;

            return new ToggleEdgeStartupBoostResponse(false, previousState);
        }
    }
}
