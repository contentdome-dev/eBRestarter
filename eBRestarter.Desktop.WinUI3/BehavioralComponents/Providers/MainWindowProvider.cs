using System;
using Microsoft.UI.Xaml;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Providers;

public sealed class MainWindowProvider : IMainWindowProvider
{
    private Window? _mainWindow;

    public Window MainWindow => _mainWindow ?? throw new InvalidOperationException("MainWindow is not set yet.");

    public void SetMainWindow(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        _mainWindow = window;
    }
}
