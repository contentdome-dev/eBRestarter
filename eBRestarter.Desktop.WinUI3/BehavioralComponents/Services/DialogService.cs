using System;
using System.Threading.Tasks;

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Desktop.WinUI3.VisualUIComponents.Dialogs;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed class DialogService(
    IDialogQueue dialogQueue,
    IMainWindowProvider mainWindowProvider,
    ILocalizationProvider localization) : IDialogService
{
    private const string CloseKey = "General_Close";
    private const string NoKey = "General_No";
    private const string YesKey = "General_Yes";

    private readonly IDialogQueue _dialogQueue = dialogQueue;
    private readonly ILocalizationProvider _localization = localization;
    private readonly IMainWindowProvider _mainWindowProvider = mainWindowProvider;

    private XamlRoot XamlRoot => _mainWindowProvider.MainWindow.Content.XamlRoot;
    private ElementTheme CurrentTheme => (_mainWindowProvider.MainWindow.Content as FrameworkElement)?.RequestedTheme ?? ElementTheme.Default;

    public async Task<bool> ShowConfirmationAsync(
        string title,
        string message,
        string? yesButtonText = null,
        string? noButtonText = null)
    {
        if (_mainWindowProvider.MainWindow.Content is FrameworkElement element)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = message,
                PrimaryButtonText = yesButtonText ?? _localization.RetrieveString(YesKey),
                CloseButtonText = noButtonText ?? _localization.RetrieveString(NoKey),
                XamlRoot = element.XamlRoot,
                RequestedTheme = element.RequestedTheme,
                DefaultButton = ContentDialogButton.Primary
            };

            return await ShowWhenPossibleAsync(dialog) == ContentDialogResult.Primary;
        }

        return false;
    }

    public async Task ShowMessageAsync(
        string title,
        string message,
        DialogIcon icon = DialogIcon.None)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = CurrentTheme,
            Title = CreateTitleContent(title, icon),
            Content = message,
            CloseButtonText = _localization.RetrieveString(CloseKey),
            DefaultButton = ContentDialogButton.Close
        };

        await ShowWhenPossibleAsync(dialog);
    }

    public async Task<bool> ShowYesNoDialogAsync(
        string title,
        string message,
        DialogIcon icon = DialogIcon.Question)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = CurrentTheme,
            Title = CreateTitleContent(title, icon),
            Content = message,
            PrimaryButtonText = _localization.RetrieveString(YesKey),
            CloseButtonText = _localization.RetrieveString(NoKey),
            DefaultButton = ContentDialogButton.Primary
        };

        return await ShowWhenPossibleAsync(dialog) == ContentDialogResult.Primary;
    }

    public Task ShowAboutDialogAsync() => ShowDialogInternalAsync<AboutDialog>();

    public Task ShowInstallAddOnDialogAsync() => ShowDialogInternalAsync<InstallAddOnDialog>();

    public Task ShowInstallAddOnInfoDialogAsync() => ShowDialogInternalAsync<InstallAddOnInfoDialog>();

    public Task ShowActivateApiDialogAsync() => ShowDialogInternalAsync<ActivateApiDialog>();

    public Task ShowTurnOffEdgeStartupBoostDialogAsync() => ShowDialogInternalAsync<TurnOffEdgeStartupBoostDialog>();

    public Task ShowDeleteBrowserContentDialogAsync() => ShowDialogInternalAsync<DeleteBrowserContentDialog>();

    public async Task<AutoLogonDialogResult?> ShowAutoLogonDialogAsync(
        string defaultUser,
        string defaultDomain,
        bool isPasswordlessEnabled,
        bool isAdmin)
    {
        AutoLogonDialog dialogInstance = null!;

        var result = await ShowDialogInternalAsync<AutoLogonDialog>(dialog =>
        {
            dialogInstance = dialog;
            dialog.SetDefaults(defaultUser, defaultDomain, isPasswordlessEnabled, isAdmin);
        });

        return AutoLogonDialogHelper.CreateResult(ToDialogChoice(result), dialogInstance);
    }

    private async Task<ContentDialogResult> ShowDialogInternalAsync<T>(Action<T>? configure = null) where T : ContentDialog, new()
    {
        var dialog = new T
        {
            XamlRoot = XamlRoot,
            RequestedTheme = CurrentTheme
        };

        configure?.Invoke(dialog);
        return await ShowWhenPossibleAsync(dialog);
    }

    private Task<ContentDialogResult> ShowWhenPossibleAsync(ContentDialog dialog) =>
        _dialogQueue.ShowWhenPossibleAsync(() => dialog.ShowAsync().AsTask());

    private static DialogChoice ToDialogChoice(ContentDialogResult result) => result switch
    {
        ContentDialogResult.Primary => DialogChoice.Primary,
        ContentDialogResult.Secondary => DialogChoice.Secondary,
        _ => DialogChoice.None
    };

    private static object CreateTitleContent(string title, DialogIcon icon)
    {
        if (DialogIconHelper.ResolveAppearance(icon) is not { } appearance)
        {
            return title;
        }

        var stackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center
        };

        var fontIcon = new FontIcon
        {
            FontFamily = new FontFamily(DialogIconHelper.IconFontFamily),
            FontSize = 24,
            Glyph = appearance.Glyph,
            Foreground = appearance.ForegroundArgb is { } argb ? new SolidColorBrush(ToColor(argb)) : null,
            VerticalAlignment = VerticalAlignment.Center
        };

        var textBlock = new TextBlock
        {
            Text = title,
            FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };

        stackPanel.Children.Add(fontIcon);
        stackPanel.Children.Add(textBlock);

        return stackPanel;
    }

    private static Color ToColor(uint argb)
    {
        var (alpha, red, green, blue) = ArgbColorHelper.ToComponents(argb);
        return ColorHelper.FromArgb(alpha, red, green, blue);
    }
}
