using System;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Services.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Providers;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed class NavigationService : INavigationHost
{
    private readonly NavigationRouteProvider _routeProvider = new();

    private Frame? _frame;

    public void AttachFrame(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        _frame = frame;
    }

    public bool NavigateTo(string key, object? parameter = null)
    {
        return NavigateTo(key, parameter, null);
    }

    public bool NavigateTo(string key, object? parameter, NavigationTransitionInfo? transitionInfo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (_frame is null)
        {
            return false;
        }

        Type? currentPageType = _frame.Content?.GetType();

        if (_routeProvider.TryResolveTarget(key, currentPageType, out Type? targetPageType) is false)
        {
            return false;
        }

        return _frame.Navigate(targetPageType, parameter, transitionInfo);
    }

    public void RegisterRoute(string key, Type pageType)
    {
        _routeProvider.RegisterRoute(key, pageType);
    }

    public string? FindRouteKey(Type pageType)
    {
        return _routeProvider.FindKey(pageType);
    }
}
