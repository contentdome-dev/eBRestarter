using System.ComponentModel;

using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Presentation.BehavioralComponents.Services;

/// <summary>
/// Opens web pages in the default browser. Only absolute http and https URLs reach the shell, so a link cannot
/// start a program or open a local file.
/// </summary>
public sealed partial class UrlLauncherService : IUrlLauncher
{
    private readonly ILogger<UrlLauncherService> _logger;
    private readonly IShellLauncher _shellLauncher;

    public UrlLauncherService(
        IShellLauncher shellLauncher,
        ILogger<UrlLauncherService> logger)
    {
        _shellLauncher = shellLauncher;
        _logger = logger;
    }

    public bool OpenUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? target)
            || (target.Scheme != Uri.UriSchemeHttps && target.Scheme != Uri.UriSchemeHttp))
        {
            LogUnsafeUrlBlocked(url);
            return false;
        }

        try
        {
            _shellLauncher.Open(target.AbsoluteUri);
            return true;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            LogOpenFailed(exception);
            return false;
        }
    }

    [LoggerMessage(EventId = LogEventIds.Security.UnsafeUrlLaunchBlocked, Level = LogLevel.Warning,
        Message = "Blocked an attempt to shell-execute a non-web URL: {Url}")]
    private partial void LogUnsafeUrlBlocked(string url);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessStartFailed, Level = LogLevel.Error,
        Message = "Opening the web URL in the default browser failed.")]
    private partial void LogOpenFailed(Exception exception);
}
