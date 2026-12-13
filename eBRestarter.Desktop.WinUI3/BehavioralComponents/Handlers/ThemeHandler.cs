using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;

using Microsoft.UI.Xaml;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Helpers.Interfaces;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Handlers;

public sealed class ThemeHandler : IThemeHandler
{
    private readonly IAppWindowHelper _appWindowHelper;
    private readonly IMainWindowProvider _mainWindowProvider;

    public ThemeHandler(
        IAppWindowHelper appWindowHelper,
        IMainWindowProvider mainWindowProvider)
    {
        _appWindowHelper = appWindowHelper;
        _mainWindowProvider = mainWindowProvider;
    }

    public AppTheme CurrentTheme { get; private set; } = AppTheme.Light;

    public void SetTheme(AppTheme theme)
    {
        bool isDark = theme == AppTheme.Dark;
        ElementTheme elementTheme = theme switch
        {
            AppTheme.Dark => ElementTheme.Dark,
            AppTheme.Light => ElementTheme.Light,
            _ => ElementTheme.Default
        };

        Window? mainWindow = _mainWindowProvider.MainWindow;

        if (mainWindow?.Content is FrameworkElement rootElement)
        {
            rootElement.RequestedTheme = elementTheme;
            _appWindowHelper.UpdateTitleBarTheme(mainWindow, elementTheme);
        }

        if (isDark)
        {
            LiveCharts.Configure(config => config.AddDarkTheme());
        }
        else
        {
            LiveCharts.Configure(config => config.AddLightTheme());
        }

        CurrentTheme = theme;
    }

    public void SetTheme(string themeName)
    {
        SetTheme(AppThemeHelper.ParseThemeName(themeName));
    }
}
