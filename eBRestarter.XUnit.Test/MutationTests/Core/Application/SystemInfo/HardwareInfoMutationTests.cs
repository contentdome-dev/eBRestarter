using Shouldly;
using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.SystemInfo;

[Trait("Category", "Mutation")]
public sealed class HardwareInfoMutationTests
{
    [Fact]
    public void Constructor_ShouldDescribeUnknownHardware()
    {
        HardwareInfo info = new();

        info.ProcessorName.ShouldBe("Unknown");
        info.GraphicsCardName.ShouldBe("Unknown");
        info.InstalledRam.ShouldBe("0 bytes");
    }
}
