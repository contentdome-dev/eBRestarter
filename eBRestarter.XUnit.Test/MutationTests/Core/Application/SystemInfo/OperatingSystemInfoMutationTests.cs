using Shouldly;
using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.SystemInfo;

[Trait("Category", "Mutation")]
public sealed class OperatingSystemInfoMutationTests
{
    [Fact]
    public void Constructor_ShouldInitializeAllTextsAsEmpty()
    {
        OperatingSystemInfo info = new();

        info.Edition.ShouldBe(string.Empty);
        info.Version.ShouldBe(string.Empty);
        info.BuildNumber.ShouldBe(string.Empty);
    }
}
