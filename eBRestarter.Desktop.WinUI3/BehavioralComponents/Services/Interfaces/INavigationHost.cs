using System;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services.Interfaces;

/// <summary>
/// WinUI side of the navigation: the main window attaches its frame, the composition root registers the pages.
/// </summary>
public interface INavigationHost : INavigationService
{
    void AttachFrame(Frame frame);

    void RegisterRoute(string key, Type pageType);

    /// <summary>The key of <paramref name="pageType"/>, or <see langword="null"/> if the page is not registered.</summary>
    string? FindRouteKey(Type pageType);

    bool NavigateTo(string key, object? parameter, NavigationTransitionInfo? transitionInfo);
}
