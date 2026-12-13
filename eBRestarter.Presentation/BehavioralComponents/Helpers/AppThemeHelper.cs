using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Theme names as they are stored in the settings ("Light", "Dark").
/// </summary>
public static class AppThemeHelper
{
    public const string DefaultThemeName = "Light";

    /// <summary>
    /// The theme to apply at startup: the saved one, otherwise the light theme.
    /// </summary>
    public static string SelectStartupThemeName(string? savedThemeName)
    {
        if (string.IsNullOrEmpty(savedThemeName))
        {
            return DefaultThemeName;
        }

        return savedThemeName;
    }

    /// <summary>
    /// Reads a theme name without regard to case. Only "Dark" selects the dark theme; every other name, also
    /// "Default" or a number, selects the light theme, so the window, the charts and the options always agree.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="themeName"/> is empty or white space.</exception>
    public static AppTheme ParseThemeName(string themeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeName);

        if (string.Equals(themeName, nameof(AppTheme.Dark), StringComparison.OrdinalIgnoreCase))
        {
            return AppTheme.Dark;
        }

        return AppTheme.Light;
    }
}
