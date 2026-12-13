using System.Collections.Concurrent;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using eBRestarter.XUnit.Test.Shared.TestDoubles;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

/// <summary>
/// Collects dispatched actions instead of running them, so a test decides when the "UI thread" applies them.
/// Background work of a view model (<c>Task.Run</c>) ends with an enqueued action; the test waits for it with a timeout.
/// </summary>
internal sealed class QueueingUiDispatcher : IUiDispatcher
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private readonly ConcurrentQueue<Action> _pending = new();
    private readonly SemaphoreSlim _enqueued = new(0);

    public List<ImmediateUiDispatcher.ManualTimer> Timers { get; } = [];

    public int PendingCount => _pending.Count;

    public bool TryEnqueue(Action action)
    {
        _pending.Enqueue(action);
        _enqueued.Release();
        return true;
    }

    public IUiTimer CreateTimer(TimeSpan interval)
    {
        ImmediateUiDispatcher.ManualTimer timer = new(interval);
        Timers.Add(timer);
        return timer;
    }

    /// <summary>Waits until <paramref name="count"/> actions were enqueued and runs them in their order.</summary>
    public async Task RunNextAsync(int count = 1)
    {
        for (int index = 0; index < count; index++)
        {
            if (!await _enqueued.WaitAsync(WaitTimeout))
            {
                throw new TimeoutException($"Only {index} of {count} expected UI actions were enqueued.");
            }

            _pending.TryDequeue(out Action? action);
            action!();
        }
    }

    /// <summary>Waits until an action was enqueued, without running it.</summary>
    public async Task WaitForPendingAsync()
    {
        if (!await _enqueued.WaitAsync(WaitTimeout))
        {
            throw new TimeoutException("No UI action was enqueued.");
        }

        _enqueued.Release();
    }

    /// <summary>Runs the actions that are already enqueued and returns their number.</summary>
    public int RunPending()
    {
        int count = 0;

        while (_enqueued.Wait(0))
        {
            _pending.TryDequeue(out Action? action);
            action!();
            count++;
        }

        return count;
    }
}
