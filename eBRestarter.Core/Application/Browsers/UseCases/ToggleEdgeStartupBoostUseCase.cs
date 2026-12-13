using Microsoft.Extensions.Logging;
using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.Application.Browsers.UseCases;

public sealed partial class ToggleEdgeStartupBoostUseCase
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
        catch (Exception ex)
        {
            LogToggleStartupBoostFailed(_logger, ex, shouldEnable);

            return new ToggleEdgeStartupBoostResponse(false, !shouldEnable);
        }
    }

    [LoggerMessage(
        EventId = LogEventIds.OperatingSystem.EdgeStartupBoostChanged,
        Level = LogLevel.Error,
        Message = "Toggling Edge startup boost to {ShouldEnable} failed.")]
    private static partial void LogToggleStartupBoostFailed(ILogger logger, Exception exception, bool shouldEnable);
}
