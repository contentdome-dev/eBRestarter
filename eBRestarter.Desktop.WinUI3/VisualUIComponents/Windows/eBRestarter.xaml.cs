using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.IO;
using eBRestarter.Application.Update.UseCases;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Helpers.Interfaces;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3;

public sealed partial class EBRestarter : Window
{
    private const string ApplicationIconFileName = "eB Restarter.ico";
    private const string AssetsFolderName = "Assets";
    private const string CommonOverviewPageTag = "CommonOverview";
    private const int NavigationFrameCacheSize = 10;

    private readonly NavigationTransitionInfo _defaultTransition = new DrillInNavigationTransitionInfo();
    private readonly INavigationHost _navigationService;

    public EBRestarter(
        IAppWindowHelper appWindowHelper,
        ManageApplicationUpdatesUseCase manageApplicationUpdatesUseCase,
        IMainWindowProvider mainWindowProvider,
        INavigationHost navigationService)
    {
        InitializeComponent();

        _navigationService = navigationService;

        mainWindowProvider.SetMainWindow(this);
        appWindowHelper.ConfigureTitleBarColors(this);

        InitializeNavigation();
        ConfigureWindowAppearance();

        TxbVersion.Text = $"v{manageApplicationUpdatesUseCase.CurrentVersion}";
    }

    private void AppTitleBar_BackRequested(TitleBar sender, object eventArgs)
    {
        if (NavigationFrame.CanGoBack is false)
        {
            return;
        }

        NavigationFrame.GoBack();
    }

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object eventArgs)
    {
        NavView.IsPaneOpen = NavView.IsPaneOpen is false;
    }

    private void ConfigureWindowAppearance()
    {
        string iconPath = Path.Combine(AppContext.BaseDirectory, AssetsFolderName, ApplicationIconFileName);

        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Maximize();
        }
    }

    private NavigationViewItem? FindMenuItemByTag(string? pageTag)
    {
        if (string.IsNullOrEmpty(pageTag))
        {
            return null;
        }

        foreach (object menuItem in NavView.MenuItems)
        {
            if (menuItem is NavigationViewItem navigationItem
                && navigationItem.Tag is string itemTag
                && string.Equals(itemTag, pageTag, StringComparison.Ordinal))
            {
                return navigationItem;
            }
        }

        return null;
    }

    private void InitializeNavigation()
    {
        NavigationFrame.CacheSize = NavigationFrameCacheSize;

        _navigationService.AttachFrame(NavigationFrame);
        NavigationFrame.Navigated += NavigationFrame_Navigated;

        _navigationService.NavigateTo(
            CommonOverviewPageTag,
            parameter: null,
            transitionInfo: _defaultTransition);
    }

    // Keeps the menu in step with the page, also when the page was opened from code or with the back button.
    private void NavigationFrame_Navigated(object sender, NavigationEventArgs eventArgs)
    {
        string? pageTag = _navigationService.FindRouteKey(eventArgs.SourcePageType);
        NavView.SelectedItem = FindMenuItemByTag(pageTag);
    }

    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs eventArgs)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(eventArgs);

        if (eventArgs.InvokedItemContainer is not NavigationViewItem navigationViewItem)
        {
            return;
        }

        if (navigationViewItem.Tag is not string pageTag)
        {
            return;
        }

        _navigationService.NavigateTo(
            pageTag,
            parameter: null,
            transitionInfo: _defaultTransition);
    }
}
