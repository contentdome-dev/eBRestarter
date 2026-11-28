using System;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Browsers.Ports.Outbound;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Common.Ports.Outbound;
using eBRestarter.Core.Application.SystemInfo.Ports.Outbound;

namespace eBRestarter.Core.Application.Browsers.UseCases;

public sealed class ToggleEdgeStartupBoostUseCase(
    IOutboundPortBrowserFactory browserFactory,
    IOutboundPortApplicationLogger<ToggleEdgeStartupBoostUseCase> logger,
    IOutboundPortBrowserConfigRepository startupService,
    IOutboundPortSystemInfoProvider osInfoProvider)
{
    private readonly IOutboundPortSystemInfoProvider _osInfoProvider = osInfoProvider;

    private readonly IOutboundPortBrowserFactory _browserFactory = browserFactory;
    private readonly IOutboundPortApplicationLogger<ToggleEdgeStartupBoostUseCase> _logger = logger;
    private readonly IOutboundPortBrowserConfigRepository _startupService = startupService;

    public bool IsEnabled() => _startupService.IsBrowserStartupBoostEnabled();

    public bool IsEdgeInstalled() => _browserFactory.Create(BrowserType.Edge).IsInstalled;

    /// <summary>Changing the setting writes to HKLM and therefore requires administrator rights.</summary>
    public bool IsUserAdministrator() => _osInfoProvider.IsUserAdministrator();

    public ToggleEdgeStartupBoostResponse Toggle(bool shouldEnable)
    {
        try
        {
            _startupService.SetBrowserStartupBoost(shouldEnable);
            return new ToggleEdgeStartupBoostResponse(true, shouldEnable);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                LogEventIds.OperatingSystem.EdgeStartupBoostChanged,
                ex,
                "Toggling Edge startup boost to {ShouldEnable} failed.",
                shouldEnable);

            return new ToggleEdgeStartupBoostResponse(false, !shouldEnable);
        }
    }
}
