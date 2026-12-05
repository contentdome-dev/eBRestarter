using eBRestarter.Core.Application.Settings.BehavioralComponents.Services;
using eBRestarter.Core.Application.Settings.Ports.Outbound;
using eBRestarter.Core.Domain.ValueObjects;

namespace eBRestarter.XUnit.Test.Shared.TestDoubles;

/// <summary>
/// Configuration repository that keeps the settings in memory and counts the writes.
/// </summary>
internal sealed class InMemoryAppConfigRepository(AppConfig? initial = null) : IOutboundPortEVisitorConfigRepository
{
    public AppConfig Stored { get; private set; } = initial ?? new AppConfig();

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
        var repository = new InMemoryAppConfigRepository(initial);
        return (new SettingsStoreService(repository), repository);
    }
}
