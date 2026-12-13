using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Pages;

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

        Loaded += (_, _) => ApplyChartPalette();
        ActualThemeChanged += (_, _) => ApplyChartPalette();
    }

    public ViewModelGeneralOverview ViewModelGeneralOverview { get; }

    /// <summary>
    /// Uses the same accent shade as AccentFillColorDefaultBrush: lighter on dark, darker on light backgrounds.
    /// </summary>
    private void ApplyChartPalette()
    {
        bool isDark = ActualTheme == ElementTheme.Dark;
        string themeKey = LightThemeKey;
        string accentColorKey = LightThemeAccentColorKey;

        if (isDark)
        {
            themeKey = DarkThemeKey;
            accentColorKey = DarkThemeAccentColorKey;
        }

        ResourceDictionary themeColors = (ResourceDictionary)Resources.ThemeDictionaries[themeKey];

        if (Microsoft.UI.Xaml.Application.Current.Resources.TryGetValue(accentColorKey, out object accent) is false)
        {
            accent = Microsoft.UI.Xaml.Application.Current.Resources[AccentColorKey];
        }

        ViewModelGeneralOverview.ApplyChartPalette(new ChartPalette(
            ToArgb((Color)accent),
            ToArgb((Color)themeColors[ChartLabelColorKey]),
            ToArgb((Color)themeColors[ChartSeparatorColorKey])));
    }

    private void Chart_SizeChanged(object sender, SizeChangedEventArgs eventArgs)
    {
        if (eventArgs.NewSize.Width != eventArgs.PreviousSize.Width)
        {
            ViewModelGeneralOverview.FitXAxisLabels(eventArgs.NewSize.Width);
        }
    }

    private void RangeSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs eventArgs)
    {
        int selectedIndex = sender.Items.IndexOf(sender.SelectedItem);

        if (selectedIndex >= 0)
        {
            ViewModelGeneralOverview.SelectedPivotIndex = selectedIndex;
        }
    }

    private static uint ToArgb(Color color)
    {
        return ArgbColorHelper.ToArgb(color.A, color.R, color.G, color.B);
    }
}
