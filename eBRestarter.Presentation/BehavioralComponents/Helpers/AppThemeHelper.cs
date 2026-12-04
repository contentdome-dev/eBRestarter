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
    public static string SelectStartupThemeName(string? savedThemeName) =>
        !string.IsNullOrEmpty(savedThemeName) ? savedThemeName : DefaultThemeName;

    /// <summary>
    /// Reads a theme name without regard to case; an unknown name falls back to the light theme.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="themeName"/> is empty or white space.</exception>
    public static AppTheme ParseThemeName(string themeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeName);

        return Enum.TryParse<AppTheme>(themeName, true, out var result)
            ? result
            : AppTheme.Light;
    }
}
