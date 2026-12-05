using eBRestarter.Core.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.Core.Application.Settings.Ports.Outbound;

/// <summary>
/// Persistence of the settings file. Only <see cref="SettingsStoreService"/> uses this port; everything else
/// reads and changes settings through <see cref="IInboundPortSettingsStore"/>.
/// </summary>
public interface IOutboundPortEVisitorConfigRepository
{
    /// <summary>
    /// Loads the persisted settings. Never fails because of a missing or corrupted file: in that case the
    /// last backup or the default settings are returned.
    /// </summary>
    /// <exception cref="IOException">The file stays locked by another program, also after a few short retries.</exception>
    AppConfig LoadConfig();

    /// <summary>
    /// Persists <paramref name="config"/> atomically: the file contains either the old or the new settings,
    /// never a partially written mix.
    /// </summary>
    void SaveConfig(AppConfig config);
}
