using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Application.Browsers.BehavioralComponents.Helpers;

/// <summary>
/// The browser the surf cycle uses: the one chosen in the settings, Edge as long as none is chosen.
/// </summary>
/// <remarks>
/// The cycle, the manual cleanup and the status display use this one rule, so they never act on different browsers.
/// </remarks>
public static class SurfBrowserHelper
{
    public const BrowserType DefaultBrowser = BrowserType.Edge;

    /// <summary>
    /// Resolves the configured browser name to a <see cref="BrowserType"/>, defaulting to <see cref="DefaultBrowser"/> when empty.
    /// </summary>
    /// <param name="selected">The browser name stored in the settings.</param>
    /// <param name="browserType">The browser to use; <see cref="DefaultBrowser"/> if the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> if the settings name a browser that eBRestarter does not know.</returns>
    public static bool TryResolve(string? selected, out BrowserType browserType)
    {
        browserType = DefaultBrowser;

        if (string.IsNullOrWhiteSpace(selected))
        {
            return true;
        }

        // Only exact names: Enum.TryParse would also accept numbers and comma lists from an edited file.
        string trimmed = selected.Trim();

        foreach (BrowserType candidate in Enum.GetValues<BrowserType>())
        {
            string candidateName = candidate.ToString();

            if (candidateName.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
            {
                browserType = candidate;
                return true;
            }
        }

        return false;
    }
}
