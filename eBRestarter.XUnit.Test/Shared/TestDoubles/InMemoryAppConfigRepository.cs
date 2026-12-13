using eBRestarter.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.Shared.TestDoubles;

/// <summary>
/// Configuration repository that keeps the settings in memory and counts the writes.
/// </summary>
internal sealed class InMemoryAppConfigRepository : IOutboundPortEVisitorConfigRepository
{
    public InMemoryAppConfigRepository(AppConfig? initial = null)
    {
        Stored = initial ?? new AppConfig();
    }

    public AppConfig Stored { get; private set; }

    public int SaveCount { get; private set; }

    /// <summary>Makes every write fail like a locked file; the repository then reports it as the real one does.</summary>
    public bool FailSaves { get; set; }

    public AppConfig LoadConfig() => Stored;

    public void SaveConfig(AppConfig config)
    {
        if (FailSaves)
        {
            throw new InvalidOperationException("The configuration file is locked.");
        }

        Stored = config;
        SaveCount++;
    }

    /// <summary>A real <see cref="SettingsStoreService"/> on top of a new in-memory repository.</summary>
    public static (SettingsStoreService Store, InMemoryAppConfigRepository Repository) CreateStore(AppConfig? initial = null)
    {
        InMemoryAppConfigRepository repository = new(initial);
        return (new SettingsStoreService(repository), repository);
    }
}
