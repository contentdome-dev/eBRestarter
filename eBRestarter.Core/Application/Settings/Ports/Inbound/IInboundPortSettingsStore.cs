using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.Core.Application.Settings.Ports.Inbound;

/// <summary>
/// Single owner of the application settings.
/// </summary>
/// <remarks>
/// Reads return the current immutable snapshot. Every change goes through <see cref="Update"/>, which
/// applies the change to the latest snapshot and persists it while holding a lock. Two components that
/// change different settings at the same time can therefore no longer overwrite each other's changes.
/// </remarks>
public interface IInboundPortSettingsStore
{
    AppConfig Current { get; }

    /// <summary>
    /// Applies <paramref name="change"/> to the current settings, persists the result and returns it.
    /// </summary>
    /// <remarks>
    /// <paramref name="change"/> may run while other threads wait, so it must be quick and must not call
    /// back into the store.
    /// </remarks>
    AppConfig Update(Func<AppConfig, AppConfig> change);

    /// <summary>
    /// Raised after a change was persisted. The handler runs on the thread that called <see cref="Update"/>.
    /// </summary>
    event EventHandler<AppConfig>? Changed;
}
