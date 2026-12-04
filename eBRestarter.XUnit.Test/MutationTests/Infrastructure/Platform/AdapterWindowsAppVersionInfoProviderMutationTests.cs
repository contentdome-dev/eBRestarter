using System.Reflection;
using Shouldly;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

[Trait("Category", "Mutation")]
public sealed class AdapterWindowsAppVersionInfoProviderMutationTests
{
    [Fact]
    public void RetrieveAppVersion_ShouldReturnTheVersionOfTheEntryAssembly()
    {
        var sut = new AdapterWindowsAppVersionInfoProvider(() => new VersionedAssembly(new Version(2, 3, 4, 5)));

        sut.RetrieveAppVersion().ShouldBe("2.3.4.5");
    }

    [Fact]
    public void RetrieveAppVersion_ShouldFallBackToVersion1_WhenThereIsNoEntryAssembly()
    {
        var sut = new AdapterWindowsAppVersionInfoProvider(() => null);

        sut.RetrieveAppVersion().ShouldBe("1.0.0.0");
    }

    [Fact]
    public void RetrieveAppVersion_ShouldFallBackToVersion1_WhenTheEntryAssemblyHasNoVersion()
    {
        var sut = new AdapterWindowsAppVersionInfoProvider(() => new VersionedAssembly(null));

        sut.RetrieveAppVersion().ShouldBe("1.0.0.0");
    }

    private sealed class VersionedAssembly(Version? version) : Assembly
    {
        public override AssemblyName GetName() => new("eBRestarter.Desktop") { Version = version };
    }
}
