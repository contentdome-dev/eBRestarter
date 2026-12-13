using System;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;
using Xunit;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Extensions;

namespace eBRestarter.XUnit.Test.UnitTests.Presentation;

[Trait("Category", "Unit")]
public class TaskExtensionsTests
{
    [Fact]
    public void Forget_WhenTaskIsNull_ThrowsArgumentNullException()
    {
        Task task = null!;
        ILogger logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);

        Should.Throw<ArgumentNullException>(() => task.Forget(logger, "TestContext"));
    }

    [Fact]
    public void Forget_WhenLoggerIsNull_ThrowsArgumentNullException()
    {
        Task task = Task.CompletedTask;
        ILogger logger = null!;

        Should.Throw<ArgumentNullException>(() => task.Forget(logger, "TestContext"));
    }

    [Fact]
    public void Forget_WhenTaskCompletesSuccessfully_DoesNotLogError()
    {
        ILogger logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        Task task = Task.CompletedTask;

        task.Forget(logger, "SuccessContext");

        logger.DidNotReceiveWithAnyArgs().Log(
            LogLevel.Error,
            Arg.Any<EventId>(),
            Arg.Any<object>(),
            Arg.Any<Exception>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public void Forget_WhenTaskAlreadyFaulted_LogsErrorSynchronously()
    {
        ILogger logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        InvalidOperationException expectedException = new("Pre-faulted task test");
        Task task = Task.FromException(expectedException);

        task.Forget(logger, "FaultedContext");

        logger.Received(1).Log(
            LogLevel.Error,
            Arg.Is<EventId>(e => e.Id == LogEventIds.RestarterCycle.FireAndForgetTaskFaulted),
            Arg.Any<object>(),
            Arg.Is<Exception>(ex => ex.InnerException == expectedException || ex == expectedException),
            Arg.Any<Func<object, Exception?, string>>());
    }

    [Fact]
    public async Task Forget_WhenTaskFaultsAsynchronously_LogsError()
    {
        ILogger logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        TaskCompletionSource tcs = new();
        InvalidOperationException expectedException = new("Async fault test");

        tcs.Task.Forget(logger, "AsyncFaultContext");

        tcs.SetException(expectedException);

        await Task.Delay(50);

        logger.Received(1).Log(
            LogLevel.Error,
            Arg.Is<EventId>(e => e.Id == LogEventIds.RestarterCycle.FireAndForgetTaskFaulted),
            Arg.Any<object>(),
            Arg.Is<Exception>(ex => ex.InnerException == expectedException || ex == expectedException),
            Arg.Any<Func<object, Exception?, string>>());
    }
}
