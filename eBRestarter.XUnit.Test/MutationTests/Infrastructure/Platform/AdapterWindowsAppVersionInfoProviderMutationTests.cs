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
        AdapterWindowsAppVersionInfoProvider sut = new(() => new VersionedAssembly(new Version(2, 3, 4, 5)));

        sut.RetrieveAppVersion().ShouldBe("2.3.4.5");
    }

    [Fact]
    public void RetrieveAppVersion_ShouldFallBackToVersion1_WhenThereIsNoEntryAssembly()
    {
        AdapterWindowsAppVersionInfoProvider sut = new(() => null);

        sut.RetrieveAppVersion().ShouldBe("1.0.0.0");
    }

    [Fact]
    public void RetrieveAppVersion_ShouldFallBackToVersion1_WhenTheEntryAssemblyHasNoVersion()
    {
        AdapterWindowsAppVersionInfoProvider sut = new(() => new VersionedAssembly(null));

        sut.RetrieveAppVersion().ShouldBe("1.0.0.0");
    }

    private sealed class VersionedAssembly : Assembly
    {
        private readonly Version? _version;

        public VersionedAssembly(Version? version)
        {
            _version = version;
        }

        public override AssemblyName GetName() => new("eBRestarter.Desktop") { Version = _version };
    }
}
