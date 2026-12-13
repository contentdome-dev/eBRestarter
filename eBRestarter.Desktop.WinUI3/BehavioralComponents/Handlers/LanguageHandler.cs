using Microsoft.Windows.Globalization;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Handlers;

public sealed class LanguageHandler : ILanguageHandler
{
    public string CurrentLanguageCode
    {
        get { return ApplicationLanguages.PrimaryLanguageOverride; }
    }
}
