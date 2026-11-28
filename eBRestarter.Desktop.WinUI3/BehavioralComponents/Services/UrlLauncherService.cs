using System;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed partial class UrlLauncherService(ILogger<UrlLauncherService> logger) : IUrlLauncher
{
    private readonly ILogger<UrlLauncherService> _logger = logger;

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
            using var _ = Process.Start(new ProcessStartInfo(target.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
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
