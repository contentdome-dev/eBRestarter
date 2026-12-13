using Microsoft.Extensions.Logging.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// The registry port is a substitute, so neither the Run key nor any policy of this machine is changed.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsStartupRepositoryMutationTests
{
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    private readonly IOutboundPortProcessInfoProvider _processInfo = Substitute.For<IOutboundPortProcessInfoProvider>();
    private readonly IOutboundPortSystemConfigurationRepository _registry = Substitute.For<IOutboundPortSystemConfigurationRepository>();

    [Fact]
    public async Task DisableAutoStartAsync_ShouldRemoveTheRunEntry()
    {
        await CreateSut().DisableAutoStartAsync();

        _registry.Received(1).DeleteUserValue(RunKey, "eBRestarter");
    }

    [Fact]
    public void DisableAutoStart_ShouldWrapTheFailure()
    {
        _registry.When(registry => registry.DeleteUserValue(Arg.Any<string>(), Arg.Any<string>())).Throw(new UnauthorizedAccessException());

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => CreateSut().DisableAutoStart());

        exception.InnerException.ShouldBeOfType<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task EnableAutoStartAsync_ShouldRegisterTheQuotedExecutable()
    {
        _processInfo.GetCurrentExecutablePath().Returns(@"C:\Apps\eBRestarter.exe");

        await CreateSut().EnableAutoStartAsync();

        _registry.Received(1).SetUserValue(RunKey, "eBRestarter", "\"C:\\Apps\\eBRestarter.exe\"");
    }

    [Fact]
    public async Task IsAutoStartEnabledAsync_ShouldBeFalse_WhenTheEntriesCannotBeEvaluated()
    {
        _registry.GetUserValues(RunKey).Returns((Dictionary<string, object>)null!);

        (await CreateSut().IsAutoStartEnabledAsync()).ShouldBeFalse();
    }

    [Fact]
    public void RetrieveStartupEntries_ShouldReturnAnEmptyList_WhenTheRegistryCannotBeRead()
    {
        _registry.GetUserValues(RunKey).Throws(new UnauthorizedAccessException());

        Dictionary<string, object> entries = CreateSut().RetrieveStartupEntries();

        entries.ShouldNotBeNull();
        entries.ShouldBeEmpty();
    }

    [Fact]
    public void SetAutoLogon_ShouldWrapAnUnexpectedFailure()
    {
        _registry.When(registry => registry.SetSystemValue(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<object>())).Throw(new IOException("busy"));

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => CreateSut().SetAutoLogon(true));

        exception.InnerException.ShouldBeOfType<IOException>();
    }

    [Fact]
    public void SetBrowserStartupBoost_ShouldAskForAdministratorRights_WhenAccessIsDenied()
    {
        _registry.When(registry => registry.SetSystemValue(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<object>())).Throw(new UnauthorizedAccessException("denied"));

        UnauthorizedAccessException exception = Should.Throw<UnauthorizedAccessException>(() => CreateSut().SetBrowserStartupBoost(false));

        exception.Message.ShouldContain("Administrator");
        exception.InnerException.ShouldBeOfType<UnauthorizedAccessException>();
    }

    [Fact]
    public void SetBrowserStartupBoost_ShouldWrapAnUnexpectedFailure()
    {
        _registry.When(registry => registry.SetSystemValue(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<object>())).Throw(new IOException("busy"));

        InvalidOperationException exception = Should.Throw<InvalidOperationException>(() => CreateSut().SetBrowserStartupBoost(true));

        exception.InnerException.ShouldBeOfType<IOException>();
    }

    private AdapterWindowsStartupRepository CreateSut() =>
        new(new FakeLogger<AdapterWindowsStartupRepository>(), _processInfo, _registry);
}
