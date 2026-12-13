using System.Collections.Concurrent;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

/// <summary>
/// Keeps posted continuations until the test runs them. An <c>async void</c> event handler that awaits while this
/// context is current only finishes when the test says so.
/// </summary>
internal sealed class ManualSynchronizationContext : SynchronizationContext
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _posted = new();
    private readonly SemaphoreSlim _postedCount = new(0);

    public override void Post(SendOrPostCallback d, object? state)
    {
        _posted.Enqueue((d, state));
        _postedCount.Release();
    }

    public override SynchronizationContext CreateCopy() => this;

    /// <summary>Runs <paramref name="action"/> with this context as the current one.</summary>
    public void Run(Action action)
    {
        SynchronizationContext? previous = Current;
        SetSynchronizationContext(this);

        try
        {
            action();
        }
        finally
        {
            SetSynchronizationContext(previous);
        }
    }

    /// <summary>Waits for the next posted continuation and runs it on the calling thread.</summary>
    public async Task RunNextAsync()
    {
        if (!await _postedCount.WaitAsync(WaitTimeout))
        {
            throw new TimeoutException("No continuation was posted.");
        }

        _posted.TryDequeue(out (SendOrPostCallback Callback, object? State) posted);
        posted.Callback(posted.State);
    }
}
