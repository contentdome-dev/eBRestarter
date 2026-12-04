using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Helpers;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class NumericInputHelperMutationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0123456789")]
    public void TryRemoveNonDigits_ShouldLeaveTheTextAlone_WhenItIsEmptyOrOnlyDigits(string? text)
    {
        bool changed = NumericInputHelper.TryRemoveNonDigits(text, 4, out string digits, out int caret);

        changed.ShouldBeFalse();
        digits.ShouldBeEmpty();
        caret.ShouldBe(4);
    }

    [Theory]
    [InlineData("1a2b3", 5, "123", 3)]
    [InlineData("12x", 1, "12", 1)]
    [InlineData(" 42 ", 2, "42", 2)]
    [InlineData("abc", 3, "", 0)]
    [InlineData("\u0661\u0662", 1, "", 0)]
    [InlineData("4\u00B2", 2, "4", 1)]
    public void TryRemoveNonDigits_ShouldKeepOnlyTheAsciiDigits_AndTheCaretWithinTheText(string text, int selectionStart, string expectedDigits, int expectedCaret)
    {
        bool changed = NumericInputHelper.TryRemoveNonDigits(text, selectionStart, out string digits, out int caret);

        changed.ShouldBeTrue();
        digits.ShouldBe(expectedDigits);
        caret.ShouldBe(expectedCaret);
    }
}
