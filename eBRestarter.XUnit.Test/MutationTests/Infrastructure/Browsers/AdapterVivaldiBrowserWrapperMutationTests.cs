using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using Shouldly;
using eBRestarter.XUnit.Test.UnitTests.Infrastructure.Browsers;
using eBRestarter.Infrastructure.Browsers.Adapters.Outbound.Chromium;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Browsers;

[Trait("Category", "Mutation")]
public sealed class AdapterVivaldiBrowserWrapperMutationTests
{
    private const string MachineUninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Vivaldi";
    private const string Wow64UninstallKey = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Vivaldi";

    private readonly BrowserTestDoubles _doubles = new();

    [Fact]
    public void BrowserVersion_ShouldPreferTheVersionRegisteredForTheUser()
    {
        _doubles.Registry.GetUserValue(MachineUninstallKey, "DisplayVersion").Returns("7.1.1 (Stable channel)");
        _doubles.Registry.GetSystemValue(MachineUninstallKey, "DisplayVersion").Returns("6.0");
        _doubles.Registry.GetSystemValue(Wow64UninstallKey, "DisplayVersion").Returns("5.0");

        CreateVivaldi().BrowserVersion.ShouldBe("7.1.1");
    }

    [Fact]
    public void BrowserVersion_ShouldPreferTheMachineRegistrationOverTheWow64Registration()
    {
        _doubles.Registry.GetSystemValue(MachineUninstallKey, "DisplayVersion").Returns("6.0.1");
        _doubles.Registry.GetSystemValue(Wow64UninstallKey, "DisplayVersion").Returns("5.0");

        CreateVivaldi().BrowserVersion.ShouldBe("6.0.1");
    }

    [Fact]
    public void BrowserVersion_ShouldUseTheWow64Registration_WhenNothingElseIsRegistered()
    {
        _doubles.Registry.GetSystemValue(Wow64UninstallKey, "DisplayVersion").Returns("5.0.2");

        CreateVivaldi().BrowserVersion.ShouldBe("5.0.2");
    }

    [Fact]
    public void BrowserVersion_ShouldFallBackToTheBeaconKey_WhenNoUninstallEntryHasAVersion()
    {
        _doubles.Registry.GetUserValue(MachineUninstallKey, "DisplayVersion").Returns(string.Empty);
        _doubles.Registry.GetUserValue(@"Software\Vivaldi\BLBeacon", "version").Returns("4.3.2");

        CreateVivaldi().BrowserVersion.ShouldBe("4.3.2");
    }

    private AdapterVivaldiBrowserWrapper CreateVivaldi() => new(
        _doubles.ProcessControl, _doubles.Registry, _doubles.FileSystem, _doubles.ProcessService, _doubles.StoragePaths,
        new FakeLogger<AdapterVivaldiBrowserWrapper>());
}
