using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using eBRestarter.Presentation.UIStateComponents.ViewModels.Dialogs;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Dialogs;

public sealed partial class DeleteBrowserContentDialog : ContentDialog
{
    public ViewModelDeleteBrowserContent ViewModelDeleteBrowserContent { get; }


    public DeleteBrowserContentDialog()
    {
        ViewModelDeleteBrowserContent = App.AppHost!.Services.GetRequiredService<ViewModelDeleteBrowserContent>();

        InitializeComponent();

        DataContext = ViewModelDeleteBrowserContent;

        Closing += OnClosing;
    }

    private void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
    {
        if (ViewModelDeleteBrowserContent.TryAllowClosing() is false)
        {
            args.Cancel = true;
        }
    }

}
