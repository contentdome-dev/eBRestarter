using eBRestarter.Application.Settings.ObjectArchetypes.Exceptions;
using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.Settings.BehavioralComponents.Services;

public sealed class SettingsStoreService : IInboundPortSettingsStore
{
    private const string SaveFailedExceptionMessage = "The settings change applies, but the configuration file could not be written.";

    private readonly IOutboundPortEVisitorConfigRepository _repository;
    private readonly Lock _gate = new();
    private AppConfig? _current;

    public SettingsStoreService(IOutboundPortEVisitorConfigRepository repository)
    {
        _repository = repository;
    }

    public event EventHandler<AppConfig>? Changed;

    public event EventHandler<SettingsNotSavedException>? SaveFailed;

    public AppConfig Current
    {
        get
        {
            lock (_gate)
            {
                if (_current is null)
                {
                    _current = _repository.LoadConfig();
                }

                return _current;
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
            if (_current is null)
            {
                _current = _repository.LoadConfig();
            }

            AppConfig current = _current;

            AppConfig? candidate = change(current);

            if (candidate is null)
            {
                throw new InvalidOperationException("A settings change must return a configuration.");
            }

            updated = candidate;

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
            SettingsNotSavedException notSaved = new(SaveFailedExceptionMessage, saveFailure);

            SaveFailed?.Invoke(this, notSaved);

            throw notSaved;
        }

        return updated;
    }
}
