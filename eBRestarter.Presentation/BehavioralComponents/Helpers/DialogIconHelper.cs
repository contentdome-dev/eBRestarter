using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Presentation.BehavioralComponents.Helpers;

/// <summary>
/// Glyph and color of the icon that a message dialog shows next to its title.
/// </summary>
public static class DialogIconHelper
{
    // Windows 10 has no Segoe Fluent Icons; all glyphs below also exist in Segoe MDL2 Assets.
    public const string IconFontFamily = "Segoe Fluent Icons,Segoe MDL2 Assets";

    private const string GlyphError = "\uE783";
    private const string GlyphInformation = "\uE946";
    private const string GlyphQuestion = "\uE9CE";
    private const string GlyphSuccess = "\uE73E";
    private const string GlyphWarning = "\uE7BA";

    private const uint CornflowerBlue = 0xFF6495ED;
    private const uint LimeGreen = 0xFF32CD32;
    private const uint Orange = 0xFFFFA500;
    private const uint Red = 0xFFFF0000;

    /// <summary>
    /// Returns <see langword="null"/> for <see cref="DialogIcon.None"/>: the title is shown as plain text.
    /// </summary>
    public static DialogIconAppearance? ResolveAppearance(DialogIcon icon)
    {
        if (icon == DialogIcon.None)
        {
            return null;
        }

        return icon switch
        {
            DialogIcon.Error => new DialogIconAppearance(GlyphError, Red),
            DialogIcon.Warning => new DialogIconAppearance(GlyphWarning, Orange),
            DialogIcon.Information => new DialogIconAppearance(GlyphInformation, CornflowerBlue),
            DialogIcon.Success => new DialogIconAppearance(GlyphSuccess, LimeGreen),
            DialogIcon.Question => new DialogIconAppearance(GlyphQuestion, null),
            _ => new DialogIconAppearance(string.Empty, null)
        };
    }
}
