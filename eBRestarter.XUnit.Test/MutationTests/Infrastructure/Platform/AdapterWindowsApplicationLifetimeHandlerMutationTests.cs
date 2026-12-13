using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using eBRestarter.Infrastructure.Platform.Adapters.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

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
    public void ExitApplication_ShouldStillReleaseTheServicesAndEndTheProcess_WhenFlushingTheLogsFails()
    {
        _loggerFactory.When(factory => factory.Dispose()).Throw(new ObjectDisposedException("logger factory"));

        new AdapterWindowsApplicationLifetimeHandler(_environmentExit, _serviceProvider).ExitApplication(5);

        ((IDisposable)_serviceProvider).Received(1).Dispose();
        _environmentExit.Received(1).Exit(5);
    }

    [Fact]
    public void ExitApplication_ShouldStillEndTheProcess_WhenReleasingTheServicesFails()
    {
        ((IDisposable)_serviceProvider).When(provider => provider.Dispose()).Throw(new InvalidOperationException("dispose failed"));

        new AdapterWindowsApplicationLifetimeHandler(_environmentExit, _serviceProvider).ExitApplication(4);

        _environmentExit.Received(1).Exit(4);
    }

    [Fact]
    public void ExitApplication_ShouldStillReleaseTheServices_WhenTheLoggerFactoryCannotBeResolved()
    {
        _serviceProvider.GetService(typeof(ILoggerFactory)).Throws(new ObjectDisposedException("service provider"));

        new AdapterWindowsApplicationLifetimeHandler(_environmentExit, _serviceProvider).ExitApplication(6);

        ((IDisposable)_serviceProvider).Received(1).Dispose();
        _environmentExit.Received(1).Exit(6);
    }

    [Fact]
    public void ExitApplication_ShouldWriteAFailedReleaseToTheTraceOutput()
    {
        _loggerFactory.When(factory => factory.Dispose()).Throw(new ObjectDisposedException("logger factory"));
        using RecordingTraceListener listener = new();
        Trace.Listeners.Add(listener);

        try
        {
            new AdapterWindowsApplicationLifetimeHandler(_environmentExit, _serviceProvider).ExitApplication(5);
        }
        finally
        {
            Trace.Listeners.Remove(listener);
        }

        listener.Messages.ShouldContain(message =>
            message.Contains("Releasing ILoggerFactory before the exit failed", StringComparison.Ordinal)
            && message.Contains(nameof(ObjectDisposedException), StringComparison.Ordinal));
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
        IServiceProvider serviceProvider = Substitute.For<IServiceProvider>();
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

    private sealed class RecordingTraceListener : TraceListener
    {
        private readonly ConcurrentQueue<string> _messages = new();

        public IReadOnlyCollection<string> Messages => _messages;

        public override void Write(string? message)
        {
            if (message is not null)
            {
                _messages.Enqueue(message);
            }
        }

        public override void WriteLine(string? message)
        {
            Write(message);
        }
    }
}
