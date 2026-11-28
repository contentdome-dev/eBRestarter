using System.Collections.ObjectModel;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;

namespace eBRestarter.Presentation.ObjectArchetypes.Constants;

public static class BrowserCacheConstants
{
    public static readonly ReadOnlyCollection<BrowserCacheDeleteOption> Options = new(
    [
            new("Cache und Cookies nicht löschen", 0),
            new("Cache und Cookies jeden Tag löschen", 1),
            new("Cache und Cookies alle 3 Tage löschen", 3),
            new("Cache und Cookies alle 7 Tage löschen", 7),
            new("Cache und Cookies alle 14 Tage löschen", 14)
    ]);
}

