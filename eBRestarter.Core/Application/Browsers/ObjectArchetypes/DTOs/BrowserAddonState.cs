namespace eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;

/// <param name="IsBrowserInstalled">Whether the browser is installed on this computer.</param>
/// <param name="IsAddonInstalled">Whether the eBesucher add-on is installed in the eBRestarter profile.</param>
public readonly record struct BrowserAddonState(bool IsBrowserInstalled, bool IsAddonInstalled);
