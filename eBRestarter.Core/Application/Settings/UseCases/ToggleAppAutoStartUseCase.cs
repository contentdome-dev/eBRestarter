using eBRestarter.Core.Application.Settings.Ports.Inbound;
using eBRestarter.Core.Application.Settings.Ports.Outbound;

namespace eBRestarter.Core.Application.Settings.UseCases;

public sealed class ToggleAppAutoStartUseCase(IInboundPortSettingsStore settingsStore, IOutboundPortAutoStartRepository autoStartRepository)
{
    private readonly IInboundPortSettingsStore _settingsStore = settingsStore;
    private readonly IOutboundPortAutoStartRepository _autoStartRepository = autoStartRepository;

    /// <summary>
    /// Restores the Windows autostart entry if the settings require it and returns the effective state.
    /// </summary>
    public async Task<bool> InitializeAndGetStateAsync()
    {
        bool isEnabledInOs = await _autoStartRepository.IsAutoStartEnabledAsync().ConfigureAwait(false);

        if (_settingsStore.Current.Settings.StartWithWindows && !isEnabledInOs)
        {
            await _autoStartRepository.EnableAutoStartAsync().ConfigureAwait(false);
            return true;
        }

        return isEnabledInOs;
    }

    public async Task ToggleAsync(bool shouldEnable)
    {
        if (shouldEnable)
        {
            await _autoStartRepository.EnableAutoStartAsync().ConfigureAwait(false);
        }
        else
        {
            await _autoStartRepository.DisableAutoStartAsync().ConfigureAwait(false);
        }

        _settingsStore.Update(config => config with { Settings = config.Settings with { StartWithWindows = shouldEnable } });
    }
}
