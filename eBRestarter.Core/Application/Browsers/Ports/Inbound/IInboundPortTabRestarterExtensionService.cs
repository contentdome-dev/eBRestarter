using eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;
using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Browsers.Ports.Inbound;

/// <summary>
/// The TabRestarter companion extension: deployment, configuration and its folder.
/// </summary>
public interface IInboundPortTabRestarterExtensionService
{
    /// <summary>Copies the extension into its target folder if it is not there yet.</summary>
    void EnsureDeployed();

    TabRestarterSettings? LoadSettings();

    /// <summary>Writes the configuration; the target URL is the surfbar of the configured eBesucher user.</summary>
    TabRestarterSettings SaveSettings(TabRestarterLanguage language, TimeSpan waitTime);

    void OpenExtensionFolder();
}
