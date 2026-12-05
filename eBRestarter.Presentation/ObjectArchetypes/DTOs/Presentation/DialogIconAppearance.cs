namespace eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;

/// <summary>
/// Icon in the title of a message dialog: a glyph of the Segoe Fluent Icons font (Segoe MDL2 Assets on Windows 10) and its color as an ARGB value
/// (0xAARRGGBB); <see langword="null"/> keeps the text color of the theme.
/// </summary>
public readonly record struct DialogIconAppearance(string Glyph, uint? ForegroundArgb);
