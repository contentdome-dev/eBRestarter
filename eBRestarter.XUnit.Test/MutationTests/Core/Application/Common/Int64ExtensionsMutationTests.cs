using System.Globalization;
using Shouldly;
using eBRestarter.Core.Application.Common.BehavioralComponents.Extensions;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Common;

[Trait("Category", "Mutation")]
public sealed class Int64ExtensionsMutationTests
{
    private const long OneKilobyte = 1024;
    private const long OneTerabyte = OneKilobyte * OneKilobyte * OneKilobyte * OneKilobyte;

    [Theory]
    [InlineData(1, "1 B")]
    [InlineData(OneKilobyte * 3 / 2, "1.5 KB")]
    [InlineData(OneTerabyte * 3 / 2, "1.5 TB")]
    [InlineData(OneTerabyte * OneKilobyte * 3 / 2, "1.5 PB")]
    [InlineData(OneTerabyte * OneKilobyte * OneKilobyte * 3 / 2, "1.5 EB")]
    [InlineData(long.MaxValue, "8.0 EB")]
    public void ToSizeSuffix_ShouldUseTheMatchingUnit(long bytes, string expected)
    {
        bytes.ToSizeSuffix(1, CultureInfo.InvariantCulture).ShouldBe(expected);
    }

    [Theory]
    [InlineData(1536, 0, "2 KB")]
    [InlineData(1536, 3, "1.500 KB")]
    [InlineData(1536, 4, "1.5000 KB")]
    [InlineData(1536, 6, "1.500000 KB")]
    [InlineData(1536, 10, "1.500000 KB")]
    [InlineData(1536, -2, "2 KB")]
    public void ToSizeSuffix_ShouldShowBetweenZeroAndSixDecimalPlaces(long bytes, int decimalPlaces, string expected)
    {
        bytes.ToSizeSuffix(decimalPlaces, CultureInfo.InvariantCulture).ShouldBe(expected);
    }

    [Fact]
    public void ToSizeSuffix_ShouldGroupThousands_WhenTheRoundedValueReachesThem()
    {
        (OneKilobyte * OneKilobyte - 1).ToSizeSuffix(0, CultureInfo.InvariantCulture).ShouldBe("1,024 KB");
    }
}
