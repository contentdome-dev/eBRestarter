using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Logging;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Presentation.BehavioralComponents.Services;

/// <summary>
/// Opens web pages in the default browser. Only absolute http and https URLs reach the shell, so a link cannot
/// start a program or open a local file.
/// </summary>
public sealed class UrlLauncherService : IUrlLauncher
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
        if (TryCreateWebUri(url, out Uri? target) is false)
        {
            _logger.LogUnsafeUrlBlocked(url);
            return false;
        }

        try
        {
            _shellLauncher.Open(target.AbsoluteUri);
            return true;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            _logger.LogOpenFailed(exception);
            return false;
        }
    }

    private static bool TryCreateWebUri(string url, [NotNullWhen(true)] out Uri? uri)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out uri) is false)
        {
            return false;
        }

        return uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp;
    }
}
