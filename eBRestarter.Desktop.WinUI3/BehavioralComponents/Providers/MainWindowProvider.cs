using System;
using Microsoft.UI.Xaml;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers;

public sealed class MainWindowProvider : IMainWindowProvider
{
    private Window? _mainWindow;

    public Window MainWindow
    {
        get
        {
            if (_mainWindow is null)
            {
                throw new InvalidOperationException("MainWindow is not set yet.");
            }

            return _mainWindow;
        }
    }

    public void SetMainWindow(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        _mainWindow = window;
    }
}
