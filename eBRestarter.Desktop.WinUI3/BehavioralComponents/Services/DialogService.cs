using System;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Desktop.WinUI3.VisualUIComponents.Dialogs;
using eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.ObjectArchetypes.Enums;
using eBRestarter.Presentation.ObjectArchetypes.Models.DialogResults;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed class DialogService(
    IMainWindowProvider mainWindowProvider,
    ILocalizationProvider localization) : IDialogService
{
    private const string CloseKey = "General_Close";
    private const string NoKey = "General_No";
    private const string YesKey = "General_Yes";

    private readonly ILocalizationProvider _localization = localization;

    private const string FontFamilySegoeFluent = "Segoe Fluent Icons";

    private const string GlyphError = "\uE783";
    private const string GlyphInformation = "\uE946";
    private const string GlyphQuestion = "\uE9CE";
    private const string GlyphSuccess = "\uE73E";
    private const string GlyphWarning = "\uE9CE";

    private readonly IMainWindowProvider _mainWindowProvider = mainWindowProvider;

    // WinUI crashes the app if a second ContentDialog opens, so further dialogs wait for their turn.
    private readonly SemaphoreSlim _dialogGate = new(1, 1);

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

        if (result == ContentDialogResult.Primary)
        {
            return AutoLogonDialogResult.Save(dialogInstance.GetCredentials(), dialogInstance.DisablePasswordlessMode);
        }

        if (result == ContentDialogResult.Secondary)
        {
            return AutoLogonDialogResult.Deactivate(dialogInstance.RestorePasswordlessMode);
        }

        return null;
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

    private async Task<ContentDialogResult> ShowWhenPossibleAsync(ContentDialog dialog)
    {
        await _dialogGate.WaitAsync();
        try
        {
            return await dialog.ShowAsync();
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    private static object CreateTitleContent(string title, DialogIcon icon)
    {
        if (icon == DialogIcon.None)
        {
            return title;
        }

        var (glyph, foreground) = icon switch
        {
            DialogIcon.Error => (GlyphError, new SolidColorBrush(Colors.Red)),
            DialogIcon.Warning => (GlyphWarning, new SolidColorBrush(Colors.Orange)),
            DialogIcon.Information => (GlyphInformation, new SolidColorBrush(Colors.CornflowerBlue)),
            DialogIcon.Success => (GlyphSuccess, new SolidColorBrush(Colors.LimeGreen)),
            DialogIcon.Question => (GlyphQuestion, null as Brush),
            _ => (string.Empty, null as Brush)
        };

        var stackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center
        };

        var fontIcon = new FontIcon
        {
            FontFamily = new FontFamily(FontFamilySegoeFluent),
            FontSize = 24,
            Glyph = glyph,
            Foreground = foreground,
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
}
