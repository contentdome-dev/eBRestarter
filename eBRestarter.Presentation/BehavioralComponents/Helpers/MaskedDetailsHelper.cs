namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Details that stay masked until the user reveals them, for example the public IP address.
/// </summary>
public static class MaskedDetailsHelper
{
    private const string HiddenValueMask = "\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022";
    private const string HideGlyph = "\uED1A";
    private const string ShowGlyph = "\uE890";

    /// <summary>
    /// The toggle button offers the action that is possible: show while hidden, hide while visible.
    /// </summary>
    public static string ToggleLabel(bool areDetailsVisible, string showText, string hideText)
    {
        return areDetailsVisible ? hideText : showText;
    }

    public static string ToggleGlyph(bool areDetailsVisible)
    {
        return areDetailsVisible ? HideGlyph : ShowGlyph;
    }

    public static string MaskUnless(string? value, bool isVisible)
    {
        if (isVisible is false)
        {
            return HiddenValueMask;
        }

        return value ?? string.Empty;
    }
}
