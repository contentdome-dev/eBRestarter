using eBRestarter.Core.Application.Settings.ObjectArchetypes.Exceptions;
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
    /// <exception cref="SettingsNotSavedException">
    /// The change applies and <see cref="Changed"/> and <see cref="SaveFailed"/> were raised, but the file could not
    /// be written.
    /// </exception>
    AppConfig Update(Func<AppConfig, AppConfig> change);

    /// <summary>
    /// Raised after a change was applied, also when writing the file failed. The handler runs on the thread that
    /// called <see cref="Update"/>.
    /// </summary>
    event EventHandler<AppConfig>? Changed;

    /// <summary>
    /// Raised when a change applies but the file could not be written, after <see cref="Changed"/> and with the
    /// exception that <see cref="Update"/> throws next. The handler runs on the thread that called <see cref="Update"/>.
    /// </summary>
    /// <remarks>
    /// A change made through data binding never passes its exception on to the user interface, so the user interface
    /// learns about the failure here.
    /// </remarks>
    event EventHandler<SettingsNotSavedException>? SaveFailed;
}
