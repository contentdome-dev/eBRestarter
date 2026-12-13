using eBRestarter.Application.Settings.Ports.Inbound;
using eBRestarter.Application.Settings.Ports.Outbound;
using eBRestarter.Domain.ValueObjects;

namespace eBRestarter.Application.Settings.UseCases;

public sealed class ToggleAppAutoStartUseCase
{
    private readonly IInboundPortSettingsStore _settingsStore;
    private readonly IOutboundPortAutoStartRepository _autoStartRepository;

    public ToggleAppAutoStartUseCase(IInboundPortSettingsStore settingsStore, IOutboundPortAutoStartRepository autoStartRepository)
    {
        _settingsStore = settingsStore;
        _autoStartRepository = autoStartRepository;
    }

    /// <summary>
    /// Restores the Windows autostart entry if the settings require it and returns the effective state.
    /// </summary>
    public async Task<bool> InitializeAndGetStateAsync()
    {
        bool isEnabledInOs = await _autoStartRepository.IsAutoStartEnabledAsync().ConfigureAwait(false);

        if (_settingsStore.Current.Settings.StartWithWindows && isEnabledInOs is false)
        {
            // Also repairs an entry that still names a moved or older program file.
            await _autoStartRepository.EnableAutoStartAsync().ConfigureAwait(false);

            // Still off if the user switched it off in the Task Manager; the options then show it as off.
            return await _autoStartRepository.IsAutoStartEnabledAsync().ConfigureAwait(false);
        }

        return isEnabledInOs;
    }

    /// <summary>
    /// Enables or disables Windows autostart, persists the preference, and returns the effective state.
    /// </summary>
    /// <returns>
    /// Whether Windows starts eBRestarter now. After switching it on this can still be <see langword="false"/>, when
    /// the Task Manager keeps the autostart of eBRestarter switched off.
    /// </returns>
    public async Task<bool> ToggleAsync(bool shouldEnable)
    {
        if (shouldEnable)
        {
            await _autoStartRepository.EnableAutoStartAsync().ConfigureAwait(false);
        }
        else
        {
            await _autoStartRepository.DisableAutoStartAsync().ConfigureAwait(false);
        }

        _settingsStore.Update(config =>
        {
            GeneralSettings updatedSettings = config.Settings with
            {
                StartWithWindows = shouldEnable
            };

            return config with
            {
                Settings = updatedSettings
            };
        });

        return shouldEnable && await _autoStartRepository.IsAutoStartEnabledAsync().ConfigureAwait(false);
    }
}
