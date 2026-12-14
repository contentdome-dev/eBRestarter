using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Earnings chart of the overview with the range selection (today, month, year).
/// </summary>
public sealed partial class UC_PointsOutput : UserControl
{
    private const string AccentColorKey = "SystemAccentColor";
    private const string ChartLabelColorKey = "ChartLabelColor";
    private const string ChartSeparatorColorKey = "ChartSeparatorColor";
    private const string DarkThemeAccentColorKey = "SystemAccentColorLight2";
    private const string DarkThemeKey = "Dark";
    private const string LightThemeAccentColorKey = "SystemAccentColorDark1";
    private const string LightThemeKey = "Light";

    public UC_PointsOutput()
    {
        ViewModelGeneralOverview = App.AppHost!.Services.GetRequiredService<ViewModelGeneralOverview>();

        InitializeComponent();

        RangeSelector.SelectedItem = RangeSelector.Items[ViewModelGeneralOverview.SelectedPivotIndex];

        Loaded += OnLoaded;
        ActualThemeChanged += OnActualThemeChanged;
    }

    public ViewModelGeneralOverview ViewModelGeneralOverview { get; }

    private static Color ResolveAccentColor(string accentColorKey)
    {
        ResourceDictionary applicationResources = Microsoft.UI.Xaml.Application.Current.Resources;

        if (applicationResources.TryGetValue(accentColorKey, out object accentValue) && accentValue is Color themeAccentColor)
        {
            return themeAccentColor;
        }

        return (Color)applicationResources[AccentColorKey];
    }

    private static uint ToArgb(Color color)
    {
        return ArgbColorHelper.ToArgb(color.A, color.R, color.G, color.B);
    }

    /// <summary>
    /// Uses the same accent shade as AccentFillColorDefaultBrush: lighter on dark, darker on light backgrounds.
    /// </summary>
    private void ApplyChartPalette()
    {
        bool isDarkTheme = ActualTheme == ElementTheme.Dark;

        string themeKey = LightThemeKey;

        string accentColorKey = LightThemeAccentColorKey;

        if (isDarkTheme)
        {
            themeKey = DarkThemeKey;

            accentColorKey = DarkThemeAccentColorKey;
        }

        ResourceDictionary themeColors = (ResourceDictionary)Resources.ThemeDictionaries[themeKey];

        Color accentColor = ResolveAccentColor(accentColorKey);
        Color labelColor = (Color)themeColors[ChartLabelColorKey];
        Color separatorColor = (Color)themeColors[ChartSeparatorColorKey];

        ChartPalette palette = new(
            ToArgb(accentColor),
            ToArgb(labelColor),
            ToArgb(separatorColor));

        ViewModelGeneralOverview.ApplyChartPalette(palette);
    }

    private void Chart_SizeChanged(object sender, SizeChangedEventArgs eventArgs)
    {
        if (eventArgs.NewSize.Width != eventArgs.PreviousSize.Width)
        {
            ViewModelGeneralOverview.FitXAxisLabels(eventArgs.NewSize.Width);
        }
    }

    private void OnActualThemeChanged(FrameworkElement sender, object eventArgs)
    {
        ApplyChartPalette();
    }

    private void OnLoaded(object sender, RoutedEventArgs eventArgs)
    {
        ApplyChartPalette();
    }

    private void RangeSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs eventArgs)
    {
        int selectedIndex = sender.Items.IndexOf(sender.SelectedItem);

        if (selectedIndex >= 0)
        {
            ViewModelGeneralOverview.SelectedPivotIndex = selectedIndex;
        }
    }
}
