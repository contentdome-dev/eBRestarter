using System;

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Services.Interfaces;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Wrappers;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Wrappers.Interfaces;
using eBRestarter.Presentation.BehavioralComponents.Providers;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed class NavigationService : INavigationHost
{
    private INavigationFrame? _frame;

    private readonly NavigationRouteProvider _routes = new();

    public void AttachFrame(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        _frame = new WinUIFrameWrapper(frame);
    }

    public bool NavigateTo(string key, object? parameter = null)
    {
        return NavigateTo(key, parameter, null);
    }

    public bool NavigateTo(string key, object? parameter, NavigationTransitionInfo? transitionInfo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (_frame is null || _routes.TryResolveTarget(key, _frame.Content?.GetType(), out Type? pageType) is false)
        {
            return false;
        }

        return _frame.Navigate(pageType, parameter!, transitionInfo!);
    }

    public void RegisterRoute(string key, Type pageType)
    {
        _routes.RegisterRoute(key, pageType);
    }

    public string? FindRouteKey(Type pageType)
    {
        return _routes.FindKey(pageType);
    }
}
