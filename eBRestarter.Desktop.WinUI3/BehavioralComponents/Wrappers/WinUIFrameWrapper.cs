using System;

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Wrappers;

public sealed class WinUIFrameWrapper : INavigationFrame
{
    private readonly Frame _frame;

    public WinUIFrameWrapper(Frame frame)
    {
        _frame = frame;
    }

    public bool CanGoBack
    {
        get { return _frame.CanGoBack; }
    }

    public object Content
    {
        get { return _frame.Content; }
    }

    public void GoBack()
    {
        _frame.GoBack();
    }

    public bool Navigate(
        Type sourcePageType,
        object parameter,
        NavigationTransitionInfo infoOverride)
    {
        ArgumentNullException.ThrowIfNull(sourcePageType);

        return _frame.Navigate(sourcePageType, parameter, infoOverride);
    }
}

