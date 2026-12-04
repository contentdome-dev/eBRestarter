using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.BehavioralComponents.Handlers;

/// <summary>
/// Tells the user that the computer restart scheduler could not be started, so scheduled restarts will not run.
/// The app shows it once the main window is visible.
/// </summary>
public sealed class SchedulerStartFailureHandler(
    IDialogService dialogService,
    ILocalizationProvider localization)
{
    private const string FallbackMessage = "Der automatische Neustart-Planer konnte nicht gestartet werden. Geplante Neustarts werden nicht ausgeführt.";
    private const string FallbackTitle = "Initialisierungsfehler";
    private const string MessageKey = "Startup_SchedulerError_Message";
    private const string TitleKey = "Startup_SchedulerError_Title";

    private readonly IDialogService _dialogService = dialogService;
    private readonly ILocalizationProvider _localization = localization;

    public async Task ShowAsync()
    {
        string title = _localization.RetrieveString(TitleKey) ?? FallbackTitle;
        string message = _localization.RetrieveString(MessageKey) ?? FallbackMessage;
        await _dialogService.ShowMessageAsync(title, message, DialogIcon.Error);
    }
}
