using System;

using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;

using Microsoft.UI.Xaml;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Helpers.Interfaces;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Handlers.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Handlers;

public sealed class ThemeHandler(
    IAppWindowHelper appWindowHelper,
    IMainWindowProvider mainWindowProvider) : IThemeHandler
{
    private readonly IAppWindowHelper _appWindowHelper = appWindowHelper;
    private readonly IMainWindowProvider _mainWindowProvider = mainWindowProvider;

    public AppTheme CurrentTheme { get; private set; } = AppTheme.Light;

    public void SetTheme(AppTheme theme)
    {
        bool isDark = theme == AppTheme.Dark;
        var elementTheme = theme switch
        {
            AppTheme.Dark => ElementTheme.Dark,
            AppTheme.Light => ElementTheme.Light,
            _ => ElementTheme.Default
        };

        var mainWindow = _mainWindowProvider.MainWindow;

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
        ArgumentException.ThrowIfNullOrWhiteSpace(themeName);

        AppTheme parsedTheme = Enum.TryParse<AppTheme>(themeName, true, out var result)
            ? result
            : AppTheme.Light;

        SetTheme(parsedTheme);
    }
}
