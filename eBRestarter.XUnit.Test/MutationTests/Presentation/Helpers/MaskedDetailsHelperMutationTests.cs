using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Helpers;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class MaskedDetailsHelperMutationTests
{
    [Theory]
    [InlineData(false, "Show")]
    [InlineData(true, "Hide")]
    public void ToggleLabel_ShouldOfferTheActionThatIsPossible(bool areDetailsVisible, string expected)
    {
        MaskedDetailsHelper.ToggleLabel(areDetailsVisible, "Show", "Hide").ShouldBe(expected);
    }

    [Theory]
    [InlineData(false, "\uE890")]
    [InlineData(true, "\uED1A")]
    public void ToggleGlyph_ShouldShowAnEyeOrACrossedOutEye(bool areDetailsVisible, string expected)
    {
        MaskedDetailsHelper.ToggleGlyph(areDetailsVisible).ShouldBe(expected);
    }

    [Fact]
    public void MaskUnless_ShouldShowTheValue_WhenTheDetailsAreVisible()
    {
        MaskedDetailsHelper.MaskUnless("203.0.113.7", true).ShouldBe("203.0.113.7");
    }

    [Fact]
    public void MaskUnless_ShouldShowNothing_WhenAVisibleValueIsMissing()
    {
        MaskedDetailsHelper.MaskUnless(null, true).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("203.0.113.7")]
    [InlineData(null)]
    public void MaskUnless_ShouldShowEightDots_WhenTheDetailsAreHidden(string? value)
    {
        MaskedDetailsHelper.MaskUnless(value, false).ShouldBe("\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022");
    }
}
