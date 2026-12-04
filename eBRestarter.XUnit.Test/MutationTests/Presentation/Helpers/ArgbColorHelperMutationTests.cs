using Shouldly;
using eBRestarter.Presentation.BehavioralComponents.Helpers;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Helpers;

[Trait("Category", "Mutation")]
public sealed class ArgbColorHelperMutationTests
{
    [Theory]
    [InlineData(0x12, 0x34, 0x56, 0x78, 0x12345678u)]
    [InlineData(0xFF, 0x00, 0x00, 0x00, 0xFF000000u)]
    [InlineData(0x00, 0xFF, 0x00, 0x00, 0x00FF0000u)]
    [InlineData(0x00, 0x00, 0xFF, 0x00, 0x0000FF00u)]
    [InlineData(0x00, 0x00, 0x00, 0xFF, 0x000000FFu)]
    public void ToArgb_ShouldPackTheComponentsAsAARRGGBB(int alpha, int red, int green, int blue, uint expected)
    {
        ArgbColorHelper.ToArgb((byte)alpha, (byte)red, (byte)green, (byte)blue).ShouldBe(expected);
    }

    [Theory]
    [InlineData(0x12345678u, 0x12, 0x34, 0x56, 0x78)]
    [InlineData(0xFF6495EDu, 0xFF, 0x64, 0x95, 0xED)]
    public void ToComponents_ShouldSplitAnAARRGGBBValue(uint argb, int alpha, int red, int green, int blue)
    {
        ArgbColorHelper.ToComponents(argb).ShouldBe(((byte)alpha, (byte)red, (byte)green, (byte)blue));
    }
}
