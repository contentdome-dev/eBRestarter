using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.IO;
using System.Linq;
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

    private readonly IAppWindowHelper _appWindowHelper;
    private readonly IMainWindowProvider _mainWindowProvider;
    private readonly INavigationHost _navigationService;

    private readonly NavigationTransitionInfo _defaultTransition = new DrillInNavigationTransitionInfo();

    public EBRestarter(
        IAppWindowHelper appWindowHelper,
        ManageApplicationUpdatesUseCase manageApplicationUpdatesUseCase,
        IMainWindowProvider mainWindowProvider,
        INavigationHost navigationService)
    {
        InitializeComponent();

        _appWindowHelper = appWindowHelper;
        _mainWindowProvider = mainWindowProvider;
        _navigationService = navigationService;

        _mainWindowProvider.SetMainWindow(this);

        _appWindowHelper.ConfigureTitleBarColors(this);

        NavigationFrame.CacheSize = NavigationFrameCacheSize;

        _navigationService.AttachFrame(NavigationFrame);
        NavigationFrame.Navigated += NavigationFrame_Navigated;

        _navigationService.NavigateTo(CommonOverviewPageTag, null, new DrillInNavigationTransitionInfo());

        IntPtr hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        WindowId windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
        AppWindow appWindow = AppWindow.GetFromWindowId(windowId);

        string iconPath = Path.Combine(AppContext.BaseDirectory, AssetsFolderName, ApplicationIconFileName);

        if (File.Exists(iconPath))
        {
            appWindow.SetIcon(iconPath);
        }

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Maximize();
        }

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
        NavView.IsPaneOpen = !NavView.IsPaneOpen;
    }

    // Keeps the menu in step with the page, also when the page was opened from code or with the back button.
    private void NavigationFrame_Navigated(object sender, NavigationEventArgs eventArgs)
    {
        string? pageTag = _navigationService.FindRouteKey(eventArgs.SourcePageType);

        NavView.SelectedItem = NavView.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(navigationItem => navigationItem.Tag is string tag && string.Equals(tag, pageTag, StringComparison.Ordinal));
    }

    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs eventArgs)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(eventArgs);

        if (eventArgs.InvokedItemContainer is not NavigationViewItem navigationViewItem ||
            navigationViewItem.Tag is not string pageTag)
        {
            return;
        }

        _navigationService.NavigateTo(
            pageTag,
            parameter: null!,
            transitionInfo: _defaultTransition);
    }
}
