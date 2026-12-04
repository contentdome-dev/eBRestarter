using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

namespace eBRestarter.XUnit.Test.MutationTests.Infrastructure.Platform;

/// <summary>
/// The exit is a substitute, so the test host keeps running; the service provider and its logger factory are substitutes too.
/// </summary>
[Trait("Category", "Mutation")]
public sealed class AdapterWindowsApplicationLifetimeHandlerMutationTests
{
    private readonly IEnvironmentExitWrapper _environmentExit = Substitute.For<IEnvironmentExitWrapper>();
    private readonly ILoggerFactory _loggerFactory = Substitute.For<ILoggerFactory>();
    private readonly IServiceProvider _serviceProvider = Substitute.For<IServiceProvider, IDisposable>();

    public AdapterWindowsApplicationLifetimeHandlerMutationTests()
    {
        _serviceProvider.GetService(typeof(ILoggerFactory)).Returns(_loggerFactory);
    }

    [Fact]
    public void ExitApplication_ShouldFlushTheLogsAndReleaseTheServices_BeforeTheProcessEnds()
    {
        new AdapterWindowsApplicationLifetimeHandler(_environmentExit, _serviceProvider).ExitApplication(3);

        Received.InOrder(() =>
        {
            _loggerFactory.Dispose();
            ((IDisposable)_serviceProvider).Dispose();
            _environmentExit.Exit(3);
        });
    }

    [Fact]
    public void ExitApplication_ShouldStillEndTheProcess_WhenReleasingTheServicesFails()
    {
        _loggerFactory.When(factory => factory.Dispose()).Throw(new ObjectDisposedException("logger factory"));

        new AdapterWindowsApplicationLifetimeHandler(_environmentExit, _serviceProvider).ExitApplication(5);

        _environmentExit.Received(1).Exit(5);
        ((IDisposable)_serviceProvider).DidNotReceive().Dispose();
    }

    [Fact]
    public void ExitApplication_ShouldReleaseTheServices_WhenThereIsNoLoggerFactory()
    {
        _serviceProvider.GetService(typeof(ILoggerFactory)).Returns((object?)null);

        new AdapterWindowsApplicationLifetimeHandler(_environmentExit, _serviceProvider).ExitApplication(0);

        ((IDisposable)_serviceProvider).Received(1).Dispose();
        _environmentExit.Received(1).Exit(0);
    }

    [Fact]
    public void ExitApplication_ShouldFlushTheLogs_WhenTheServiceProviderCannotBeReleased()
    {
        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(ILoggerFactory)).Returns(_loggerFactory);

        new AdapterWindowsApplicationLifetimeHandler(_environmentExit, serviceProvider).ExitApplication(2);

        _loggerFactory.Received(1).Dispose();
        _environmentExit.Received(1).Exit(2);
    }

    [Fact]
    public void ExitApplication_ShouldOnlyEndTheProcess_WithoutServiceProvider()
    {
        new AdapterWindowsApplicationLifetimeHandler(_environmentExit).ExitApplication(1);

        _environmentExit.Received(1).Exit(1);
        _serviceProvider.ReceivedCalls().ShouldBeEmpty();
    }
}
