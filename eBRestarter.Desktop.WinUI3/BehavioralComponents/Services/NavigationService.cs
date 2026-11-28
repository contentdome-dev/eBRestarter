using System;
using System.Collections.Generic;

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Services.Interfaces;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Wrappers;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Wrappers.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed class NavigationService : INavigationHost
{
    private INavigationFrame? _frame;

    private readonly Dictionary<string, Type> _pages = new(StringComparer.Ordinal);

    public void AttachFrame(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        _frame = new WinUIFrameWrapper(frame);
    }

    public bool NavigateTo(string key, object? parameter = null) => NavigateTo(key, parameter, null);

    public bool NavigateTo(string key, object? parameter, NavigationTransitionInfo? transitionInfo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (_frame is null)
        {
            return false;
        }

        if (!_pages.TryGetValue(key, out var pageType))
        {
            return false;
        }

        if (_frame.Content?.GetType() == pageType)
        {
            return false;
        }

        return _frame.Navigate(pageType, parameter!, transitionInfo!);
    }

    public void RegisterRoute(string key, Type pageType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(pageType);

        _pages.TryAdd(key, pageType);
    }
}
