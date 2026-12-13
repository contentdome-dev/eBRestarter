using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace eBRestarter.XUnit.Test.MutationTests.Presentation.TestDoubles;

/// <summary>
/// Logger that records level, event id and the thread of every entry, but not the message text.
/// </summary>
internal sealed class ThreadRecordingLogger : ILogger
{
    private readonly ConcurrentQueue<Entry> _entries = new();

    public IReadOnlyList<Entry> Entries => _entries.ToArray();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        _entries.Enqueue(new Entry(logLevel, eventId.Id, Environment.CurrentManagedThreadId, exception));
    }

    internal sealed record Entry(LogLevel Level, int EventId, int ThreadId, Exception? Exception);
}
