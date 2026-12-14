using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Desktop.WinUI3.VisualUIComponents.Dialogs;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Threading.Tasks;
using Windows.UI;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed class DialogService : IDialogService
{
    private const string CloseKey = "General_Close";
    private const string NoKey = "General_No";
    private const double TitleIconFontSize = 24;
    private const double TitleSpacing = 12;
    private const double TitleTextFontSize = 20;
    private const string YesKey = "General_Yes";

    private readonly IDialogQueue _dialogQueue;
    private readonly ILocalizationProvider _localization;
    private readonly IMainWindowProvider _mainWindowProvider;

    public DialogService(
        IDialogQueue dialogQueue,
        IMainWindowProvider mainWindowProvider,
        ILocalizationProvider localization)
    {
        _dialogQueue = dialogQueue;
        _mainWindowProvider = mainWindowProvider;
        _localization = localization;
    }

    public async Task<bool> ShowConfirmationAsync(string title, string message, string? yesButtonText = null, string? noButtonText = null)
    {
        if (_mainWindowProvider.MainWindow.Content is not FrameworkElement element)
        {
            return false;
        }

        ContentDialog dialog = new()
        {
            Title = title,
            Content = message,
            PrimaryButtonText = ResolveButtonText(yesButtonText, YesKey),
            CloseButtonText = ResolveButtonText(noButtonText, NoKey),
            XamlRoot = element.XamlRoot,
            RequestedTheme = element.RequestedTheme,
            DefaultButton = ContentDialogButton.Primary
        };

        ContentDialogResult result = await ShowWhenPossibleAsync(dialog);

        return result == ContentDialogResult.Primary;
    }

    public async Task ShowMessageAsync(string title, string message, DialogIcon icon = DialogIcon.None)
    {
        ContentDialog dialog = new()
        {
            Title = CreateTitleContent(title, icon),
            Content = message,
            CloseButtonText = _localization.RetrieveString(CloseKey),
            DefaultButton = ContentDialogButton.Close
        };

        await ShowDialogAsync(dialog);
    }

    public async Task<bool> ShowYesNoDialogAsync(string title, string message, DialogIcon icon = DialogIcon.Question)
    {
        ContentDialog dialog = new()
        {
            Title = CreateTitleContent(title, icon),
            Content = message,
            PrimaryButtonText = _localization.RetrieveString(YesKey),
            CloseButtonText = _localization.RetrieveString(NoKey),
            DefaultButton = ContentDialogButton.Primary
        };

        ContentDialogResult result = await ShowDialogAsync(dialog);

        return result == ContentDialogResult.Primary;
    }

    public async Task ShowAboutDialogAsync()
    {
        await ShowDialogInternalAsync<AboutDialog>();
    }

    public async Task ShowInstallAddOnDialogAsync()
    {
        await ShowDialogInternalAsync<InstallAddOnDialog>();
    }

    public async Task ShowInstallAddOnInfoDialogAsync()
    {
        await ShowDialogInternalAsync<InstallAddOnInfoDialog>();
    }

    public async Task ShowActivateApiDialogAsync()
    {
        await ShowDialogInternalAsync<ActivateApiDialog>();
    }

    public async Task ShowTurnOffEdgeStartupBoostDialogAsync()
    {
        await ShowDialogInternalAsync<TurnOffEdgeStartupBoostDialog>();
    }

    public async Task ShowDeleteBrowserContentDialogAsync()
    {
        await ShowDialogInternalAsync<DeleteBrowserContentDialog>();
    }

    public async Task<AutoLogonDialogResult?> ShowAutoLogonDialogAsync(string defaultUser, string defaultDomain, bool isPasswordlessEnabled, bool isAdmin)
    {
        AutoLogonDialog dialog = new();

        dialog.SetDefaults(defaultUser, defaultDomain, isPasswordlessEnabled, isAdmin);

        ContentDialogResult result = await ShowDialogAsync(dialog);

        return AutoLogonDialogHelper.CreateResult(ToDialogChoice(result), dialog);
    }

    private static object CreateTitleContent(string title, DialogIcon icon)
    {
        DialogIconAppearance? nullableAppearance = DialogIconHelper.ResolveAppearance(icon);

        if (nullableAppearance.HasValue is false)
        {
            return title;
        }

        DialogIconAppearance appearance = nullableAppearance.Value;

        StackPanel stackPanel = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = TitleSpacing,
            VerticalAlignment = VerticalAlignment.Center
        };

        SolidColorBrush? foreground = null;

        if (appearance.ForegroundArgb.HasValue)
        {
            foreground = new SolidColorBrush(ToColor(appearance.ForegroundArgb.Value));
        }

        FontIcon fontIcon = new()
        {
            FontFamily = new FontFamily(DialogIconHelper.IconFontFamily),
            FontSize = TitleIconFontSize,
            Glyph = appearance.Glyph,
            Foreground = foreground,
            VerticalAlignment = VerticalAlignment.Center
        };

        TextBlock textBlock = new()
        {
            Text = title,
            FontSize = TitleTextFontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };

        stackPanel.Children.Add(fontIcon);
        stackPanel.Children.Add(textBlock);

        return stackPanel;
    }

    private static Color ToColor(uint argb)
    {
        (byte alpha, byte red, byte green, byte blue) = ArgbColorHelper.ToComponents(argb);

        return ColorHelper.FromArgb(alpha, red, green, blue);
    }

    private static DialogChoice ToDialogChoice(ContentDialogResult result)
    {
        return result switch
        {
            ContentDialogResult.Primary => DialogChoice.Primary,

            ContentDialogResult.Secondary => DialogChoice.Secondary,

            _ => DialogChoice.None,
        };
    }

    private string ResolveButtonText(string? customText, string fallbackKey)
    {
        if (customText is not null)
        {
            return customText;
        }

        return _localization.RetrieveString(fallbackKey);
    }

    private ElementTheme RetrieveCurrentTheme()
    {
        if (_mainWindowProvider.MainWindow.Content is FrameworkElement element)
        {
            return element.RequestedTheme;
        }

        return ElementTheme.Default;
    }

    private XamlRoot RetrieveXamlRoot()
    {
        return _mainWindowProvider.MainWindow.Content.XamlRoot;
    }

    private async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        dialog.XamlRoot = RetrieveXamlRoot();
        dialog.RequestedTheme = RetrieveCurrentTheme();

        return await ShowWhenPossibleAsync(dialog);
    }

    private async Task ShowDialogInternalAsync<TDialog>() where TDialog : ContentDialog, new()
    {
        await ShowDialogAsync(new TDialog());
    }

    private async Task<ContentDialogResult> ShowWhenPossibleAsync(ContentDialog dialog)
    {
        return await _dialogQueue.ShowWhenPossibleAsync(() => dialog.ShowAsync().AsTask());
    }
}
