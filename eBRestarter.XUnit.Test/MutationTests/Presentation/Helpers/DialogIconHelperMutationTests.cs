using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Helpers;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;
using eBRestarter.Presentation.ObjectArchetypes.Enums;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class DialogIconHelperMutationTests
{
    [Fact]
    public void ResolveAppearance_ShouldShowNoIcon_ForPlainMessages()
    {
        DialogIconHelper.ResolveAppearance(DialogIcon.None).ShouldBeNull();
    }

    public static TheoryData<DialogIcon, string, uint?> IconAppearances => new()
    {
        { DialogIcon.Error, "\uE783", 0xFFFF0000 },
        { DialogIcon.Information, "\uE946", 0xFF6495ED },
        { DialogIcon.Success, "\uE73E", 0xFF32CD32 },
        { DialogIcon.Question, "\uE9CE", null },
        // Warning triangle; before, warnings showed the question mark.
        { DialogIcon.Warning, "\uE7BA", 0xFFFFA500 },
        { (DialogIcon)99, "", null },
    };

    [Theory]
    [MemberData(nameof(IconAppearances))]
    public void ResolveAppearance_ShouldUseTheGlyphAndColorOfTheIcon(DialogIcon icon, string glyph, uint? foregroundArgb)
    {
        DialogIconHelper.ResolveAppearance(icon).ShouldBe(new DialogIconAppearance(glyph, foregroundArgb));
    }

    [Fact]
    public void IconFontFamily_ShouldFallBackToTheSymbolFontOfWindows10()
    {
        DialogIconHelper.IconFontFamily.ShouldBe("Segoe Fluent Icons,Segoe MDL2 Assets");
    }
}
