namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Display of the restarter agent card: countdown and the start/stop button.
/// </summary>
public static class RestartTaskDisplayHelper
{
    private const double InactiveCountdownOpacity = 0.45;
    private const string StartGlyph = "\uE768";
    private const string StopGlyph = "\uE71A";

    /// <summary>
    /// A stopped agent shows a dimmed countdown, so the zero does not read as an imminent restart.
    /// </summary>
    public static double CountdownOpacity(bool isActive)
    {
        if (isActive)
        {
            return 1;
        }

        return InactiveCountdownOpacity;
    }

    public static string StartStopGlyph(bool isActive)
    {
        if (isActive)
        {
            return StopGlyph;
        }

        return StartGlyph;
    }

    public static string StartStopLabel(bool isActive, string startText, string stopText)
    {
        if (isActive)
        {
            return stopText;
        }

        return startText;
    }
}
