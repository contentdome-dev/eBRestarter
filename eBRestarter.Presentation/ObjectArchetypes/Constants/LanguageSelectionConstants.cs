using System.Collections.ObjectModel;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Options;

namespace eBRestarter.Presentation.ObjectArchetypes.Constants;

public static class LanguageSelectionConstants
{
    public static readonly ReadOnlyCollection<LanguageOption> Options = new(
    [
        new("Deutsch", 0),
        new("Englisch", 1)
    ]);
}
