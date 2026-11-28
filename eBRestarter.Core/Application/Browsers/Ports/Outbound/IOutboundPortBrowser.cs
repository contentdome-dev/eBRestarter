using eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Browsers.Ports.Outbound;

/// <summary>
/// A browser that eBRestarter runs in its own, dedicated profile.
/// </summary>
/// <remarks>
/// Every operation (start, close, running check, cache paths, extension check) targets only the
/// eBRestarter profile. Browser windows the user opened with their own profiles are never touched.
/// </remarks>
public interface IOutboundPortBrowser
{
    string DisplayName { get; }
    string IconPath { get; }
    string DownloadUrl { get; }

    BrowserType Type { get; }
    string BrowserVersion { get; }
    bool IsInstalled { get; }
    string ExtensionInstallUrl { get; }

    /// <summary>
    /// <see langword="true"/> while at least one browser process runs with the eBRestarter profile.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Opens <paramref name="url"/> in the eBRestarter profile. Starts the browser if necessary.
    /// </summary>
    bool Start(string url);

    /// <summary>
    /// Asks the browser instance of the eBRestarter profile to close and terminates it if it is still
    /// running after a grace period.
    /// </summary>
    Task CloseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Cache, cookie and extension directories of the eBRestarter profile.
    /// </summary>
    BrowserPaths ResolvePaths();

    bool IsExtensionInstalled(string? extensionId = null);
}
