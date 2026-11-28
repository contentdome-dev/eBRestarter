using eBRestarter.Core.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;

/// <summary>
/// Configuration of the TabRestarter browser extension.
/// </summary>
/// <param name="TargetUrl">The page the extension watches and reloads (the personal surfbar URL).</param>
/// <param name="WaitTime">How long a tab may hang before the extension reloads it.</param>
public sealed record TabRestarterSettings(TabRestarterLanguage Language, string TargetUrl, TimeSpan WaitTime);
