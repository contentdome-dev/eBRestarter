using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace eBRestarter.Presentation.BehavioralComponents.Providers;

/// <summary>
/// The pages of the navigation, each registered under a key.
/// </summary>
public sealed class NavigationRouteProvider
{
    private readonly Dictionary<string, Type> _pages = [with(StringComparer.Ordinal)];

    /// <summary>
    /// Registers <paramref name="pageType"/> under <paramref name="key"/>; a key keeps the page it was registered with first.
    /// </summary>
    public void RegisterRoute(string key, Type pageType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(pageType);

        _pages.TryAdd(key, pageType);
    }

    /// <summary>
    /// Returns the key <paramref name="pageType"/> is registered under, or <see langword="null"/> if it has none.
    /// </summary>
    public string? FindKey(Type pageType)
    {
        ArgumentNullException.ThrowIfNull(pageType);

        foreach ((string? key, Type? registeredType) in _pages)
        {
            if (registeredType == pageType)
            {
                return key;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the page to navigate to, or <see langword="false"/> if <paramref name="key"/> is unknown or its page
    /// is already shown.
    /// </summary>
    /// <param name="key">The key of the page.</param>
    /// <param name="currentPageType">The type of the page that is shown now, <see langword="null"/> if none.</param>
    /// <param name="pageType">The page registered under <paramref name="key"/>.</param>
    public bool TryResolveTarget(string key, Type? currentPageType, [NotNullWhen(true)] out Type? pageType)
    {
        if (!_pages.TryGetValue(key, out pageType))
        {
            return false;
        }

        return currentPageType != pageType;
    }
}
