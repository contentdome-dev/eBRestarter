namespace eBRestarter.Application.Browsers.ObjectArchetypes.DTOs;

/// <summary>
/// Installation state of a browser and the eBesucher add-on in the eBRestarter profile.
/// </summary>
/// <param name="IsBrowserInstalled">Whether the browser is installed on this computer.</param>
/// <param name="IsAddonInstalled">Whether the eBesucher add-on is installed in the eBRestarter profile.</param>
public readonly record struct BrowserAddonState(bool IsBrowserInstalled, bool IsAddonInstalled);
