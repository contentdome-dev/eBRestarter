using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;

public interface IThemeHandler
{
    AppTheme CurrentTheme { get; }

    void SetTheme(AppTheme theme);

    void SetTheme(string themeName);
}
