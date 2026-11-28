namespace eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;

public sealed record BrowserPaths(
    List<string> CacheDirs,
    List<string> CookiesDirs,
    List<string> ExtensionsDirs
);
