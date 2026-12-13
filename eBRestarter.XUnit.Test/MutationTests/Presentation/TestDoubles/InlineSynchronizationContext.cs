namespace eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

/// <summary>
/// Runs posted callbacks immediately. <see cref="Progress{T}"/> captures the context when it is created, so progress
/// reports of a view model arrive synchronously instead of on the thread pool.
/// </summary>
internal sealed class InlineSynchronizationContext : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state)
    {
        d(state);
    }

    public override void Send(SendOrPostCallback d, object? state)
    {
        d(state);
    }

    public override SynchronizationContext CreateCopy() => this;

    /// <summary>
    /// Installs the context on the current thread until the returned scope is disposed. Only use it around synchronous
    /// code, so that the scope ends on the thread it started on.
    /// </summary>
    public static IDisposable Install()
    {
        SynchronizationContext? previous = Current;
        SetSynchronizationContext(new InlineSynchronizationContext());
        return new Scope(previous);
    }

    private sealed class Scope : IDisposable
    {
        private readonly SynchronizationContext? _previous;

        public Scope(SynchronizationContext? previous)
        {
            _previous = previous;
        }

        public void Dispose()
        {
            SetSynchronizationContext(_previous);
        }
    }
}
