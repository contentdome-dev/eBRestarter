namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Parameters that are passed to a page when navigating to it.
/// </summary>
public static class NavigationParameterHelper
{
    /// <summary>
    /// Reads a position, for example the section of the options page, from a number or a numeric text.
    /// </summary>
    public static bool TryGetIndex(object? parameter, out int index)
    {
        if (parameter is int number)
        {
            index = number;
            return true;
        }

        index = 0;

        return parameter is string text && int.TryParse(text, out index);
    }
}
