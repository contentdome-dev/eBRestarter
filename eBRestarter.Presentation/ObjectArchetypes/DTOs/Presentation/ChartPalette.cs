namespace eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;

/// <summary>
/// Colors of the earnings chart as ARGB values (0xAARRGGBB). The view supplies them for its current theme,
/// because only the view knows the theme and the accent color of the user.
/// </summary>
public readonly record struct ChartPalette(uint SeriesColor, uint LabelColor, uint SeparatorColor);
