using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;

/// <summary>
/// Configuration of the TabRestarter browser extension.
/// </summary>
/// <param name="TargetUrl">The page the extension watches and reloads (the personal surfbar URL).</param>
/// <param name="WaitTime">
/// How long a tab may hang before the extension reloads it, from <see cref="MinimumWaitMinutes"/> to
/// <see cref="MaximumWaitMinutes"/> minutes.
/// </param>
public sealed record TabRestarterSettings(TabRestarterLanguage Language, string TargetUrl, TimeSpan WaitTime)
{
    /// <summary>The extension sets its timers to at least one minute.</summary>
    public const int MinimumWaitMinutes = 1;

    /// <summary>
    /// The config file of the extension holds the wait time in milliseconds as a 32-bit number. 35 791 minutes
    /// (about 24.8 days) is the longest whole number of minutes that fits; the popup of the extension has the same limit.
    /// </summary>
    public const int MaximumWaitMinutes = 35_791;
}
