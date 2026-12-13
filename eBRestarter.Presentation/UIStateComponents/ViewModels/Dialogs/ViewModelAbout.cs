using System.Collections.ObjectModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using eBRestarter.Application.Update.UseCases;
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

        foreach (IconCredit iconCredit in iconCreditProvider.GetIconCredits())
        {
            IconCredits.Add(iconCredit);
        }
    }

    [ObservableProperty]
    public partial string AppVersion { get; set; }

    /// <summary>
    /// Copyright notice from Directory.Build.props. The Windows SDK license requires the app to show one.
    /// </summary>
    public string Copyright { get; } = ReadCopyright();

    public ObservableCollection<IconCredit> IconCredits { get; } = [];

    private static string ReadCopyright()
    {
        AssemblyCopyrightAttribute? attribute = typeof(ViewModelAbout).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>();
        return attribute?.Copyright ?? string.Empty;
    }
}
