using eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;

namespace eBRestarter.Application.Browsers.Ports.Outbound;

/// <summary>
/// The configuration file inside the TabRestarter extension folder.
/// </summary>
public interface IOutboundPortTabRestarterConfigRepository
{
    /// <summary><see langword="null"/> when no configuration was written yet.</summary>
    TabRestarterSettings? Load();

    void Save(TabRestarterSettings settings);
}
