using System;
using Microsoft.Windows.Globalization;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Handlers;

public sealed class LanguageHandler : ILanguageHandler
{
    public string CurrentLanguageCode => ApplicationLanguages.PrimaryLanguageOverride;

    public void SetLanguageOption(string languageCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(languageCode);

        ApplicationLanguages.PrimaryLanguageOverride = languageCode;
    }
}
