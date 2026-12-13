using eBRestarter.Application.Browsers.ObjectArchetypes.Enums;

namespace eBRestarter.Application.Cleanup.ObjectArchetypes.DTOs;

public sealed record DeleteBrowserContentRequest(
    BrowserType BrowserType,
    bool DeleteCookies,
    bool DeleteCache,
    bool ForceCloseProcess);

