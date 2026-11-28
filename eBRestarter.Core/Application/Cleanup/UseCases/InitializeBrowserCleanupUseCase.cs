using eBRestarter.Core.Application.Settings.Ports.Inbound;

namespace eBRestarter.Core.Application.Cleanup.UseCases;

/// <summary>
/// Moves a cleanup that is due today to the next interval when the application starts.
/// </summary>
public sealed class InitializeBrowserCleanupUseCase(IInboundPortSettingsStore settingsStore, TimeProvider timeProvider)
{
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;
    private readonly TimeProvider _timeProvider = timeProvider;

    public void Execute()
    {
        DateTime today = _timeProvider.GetLocalNow().Date;

        _settingsStore.Update(config =>
        {
            int intervalDays = config.Browser.DeleteBrowserCacheIntervalDays;

            return config.Browser.NextBrowserDeleteCacheDate == today && intervalDays > 0
                ? config with { Browser = config.Browser.WithNextCleanupDate(today.AddDays(intervalDays)) }
                : config;
        });
    }
}
