using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using eBRestarter.Core.Application.Update.UseCases;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;

namespace eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

public sealed partial class ViewModelAbout : ObservableObject
{
    private const string KeyAboutVersionPrefix = "About_VersionPrefix";

    public ViewModelAbout(
        ManageApplicationUpdatesUseCase manageApplicationUpdatesUseCase,
        IIconCreditProvider iconCreditProvider,
        ILocalizationProvider localization)
    {
        AppVersion = $"{localization.RetrieveString(KeyAboutVersionPrefix)} {manageApplicationUpdatesUseCase.CurrentVersion}";

        foreach (var iconCredit in iconCreditProvider.GetIconCredits())
        {
            IconCredits.Add(iconCredit);
        }
    }

    [ObservableProperty]
    public partial string AppVersion { get; set; }

    public ObservableCollection<IconCredit> IconCredits { get; } = [];
}
