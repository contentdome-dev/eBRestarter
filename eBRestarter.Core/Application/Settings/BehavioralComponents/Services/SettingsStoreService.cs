using eBRestarter.Core.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.Core.Application.Settings.BehavioralComponents.Services;

public sealed class SettingsStoreService(IOutboundPortEVisitorConfigRepository repository) : IInboundPortSettingsStore
{
    private const string SaveFailedExceptionMessage = "The settings change applies, but the configuration file could not be written.";

    private readonly IOutboundPortEVisitorConfigRepository _repository = repository;
    private readonly Lock _gate = new();
    private AppConfig? _current;

    public event EventHandler<AppConfig>? Changed;

    public event EventHandler<SettingsNotSavedException>? SaveFailed;

    public AppConfig Current
    {
        get
        {
            lock (_gate)
            {
                return _current ??= _repository.LoadConfig();
            }
        }
    }

    public AppConfig Update(Func<AppConfig, AppConfig> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        AppConfig updated;
        InvalidOperationException? saveFailure = null;

        lock (_gate)
        {
            var current = _current ??= _repository.LoadConfig();
            updated = change(current) ?? throw new InvalidOperationException("A settings change must return a configuration.");

            if (updated == current)
            {
                return current;
            }

            try
            {
                _repository.SaveConfig(updated);
            }
            catch (InvalidOperationException exception)
            {
                saveFailure = exception;
            }

            // The change applies even if the file cannot be written: a locked file (virus scanner, backup) must not
            // undo a schedule that was just advanced, or a due cleanup or restart would repeat at every check.
            _current = updated;
        }

        Changed?.Invoke(this, updated);

        if (saveFailure is not null)
        {
            var notSaved = new SettingsNotSavedException(SaveFailedExceptionMessage, saveFailure);
            SaveFailed?.Invoke(this, notSaved);

            throw notSaved;
        }

        return updated;
    }
}
