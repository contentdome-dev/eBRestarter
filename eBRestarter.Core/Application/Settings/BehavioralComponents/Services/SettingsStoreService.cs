using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.Core.Application.Settings.BehavioralComponents.Services;

public sealed class SettingsStoreService(IOutboundPortEVisitorConfigRepository repository) : IInboundPortSettingsStore
{
    private readonly IOutboundPortEVisitorConfigRepository _repository = repository;
    private readonly Lock _gate = new();
    private AppConfig? _current;

    public event EventHandler<AppConfig>? Changed;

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

        lock (_gate)
        {
            var current = _current ??= _repository.LoadConfig();
            updated = change(current) ?? throw new InvalidOperationException("A settings change must return a configuration.");

            if (updated == current)
            {
                return current;
            }

            _repository.SaveConfig(updated);
            _current = updated;
        }

        Changed?.Invoke(this, updated);

        return updated;
    }
}
