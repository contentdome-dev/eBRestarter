using Microsoft.Extensions.Logging;
using Shouldly;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Extensions;
using eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.Extensions;

[Trait("Category", "Mutation")]
public sealed class TaskExtensionsMutationTests
{
    [Fact]
    public void Forget_ShouldLogTheFaultOnTheCompletingThread_WhenAPendingTaskFaults()
    {
        var logger = new ThreadRecordingLogger();
        var completion = new TaskCompletionSource();
        completion.Task.Forget(logger, "Context");

        completion.SetException(new InvalidOperationException("Faulted"));

        // The continuation runs synchronously, so the fault is logged before SetException returns.
        var entry = logger.Entries.ShouldHaveSingleItem();
        entry.ThreadId.ShouldBe(Environment.CurrentManagedThreadId);
        entry.Level.ShouldBe(LogLevel.Error);
        entry.EventId.ShouldBe(LogEventIds.RestarterCycle.FireAndForgetTaskFaulted);
    }

    [Fact]
    public void Forget_ShouldLogNothing_WhenAPendingTaskCompletes()
    {
        var logger = new ThreadRecordingLogger();
        var completion = new TaskCompletionSource();
        completion.Task.Forget(logger, "Context");

        completion.SetResult();

        logger.Entries.ShouldBeEmpty();
    }

    [Fact]
    public void Forget_ShouldLogNothing_WhenACompletedTaskWasCanceled()
    {
        var logger = new ThreadRecordingLogger();

        Task.FromCanceled(new CancellationToken(canceled: true)).Forget(logger, "Context");

        logger.Entries.ShouldBeEmpty();
    }
}
