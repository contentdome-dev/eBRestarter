using System.Collections.Generic;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;

namespace eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;

public interface IUIOptionsProvider
{
    IEnumerable<LanguageOption> GetAvailableLanguages();

    IEnumerable<ComputerRestartOption> GetComputerRestartOptions();

    IEnumerable<BrowserCacheDeleteOption> GetBrowserCacheOptions();

    IEnumerable<ThemeOption> GetAvailableThemes();
}
