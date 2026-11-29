namespace eBRestarter.Core.Application.Browsers.ObjectArchetypes.DTOs;

public sealed record BrowserPaths(
    List<string> CacheDirs,
    List<string> CookiesDirs,
    List<string> ExtensionsDirs
)
{
    /// <summary>
    /// Cookie files that are not in one of the <see cref="CookiesDirs"/>.
    /// </summary>
    public List<string> CookieFiles { get; init; } = [];
}
