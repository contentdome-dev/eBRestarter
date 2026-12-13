using Microsoft.Extensions.Time.Testing;

namespace eBRestarter.XUnit.Test.MutationTests.Core.TestDoubles;

/// <summary>
/// Fake clock that also records the timers created through it, so a test can check that a component
/// creates only one timer and releases it again.
/// </summary>
internal sealed class TrackingTimeProvider : TimeProvider
{
    private readonly Lock _gate = new();
    private readonly List<TrackedTimer> _timers = [];

    public FakeTimeProvider Clock { get; } = new();

    public int CreatedTimerCount
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count;
            }
        }
    }

    public int ActiveTimerCount
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count(timer => !timer.IsDisposed);
            }
        }
    }

    public override TimeZoneInfo LocalTimeZone => Clock.LocalTimeZone;

    public override long TimestampFrequency => Clock.TimestampFrequency;

    public override DateTimeOffset GetUtcNow() => Clock.GetUtcNow();

    public override long GetTimestamp() => Clock.GetTimestamp();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        TrackedTimer timer = new(Clock.CreateTimer(callback, state, dueTime, period));

        lock (_gate)
        {
            _timers.Add(timer);
        }

        return timer;
    }

    /// <summary>
    /// Moves the clock to <paramref name="localTime"/> in the time zone of this machine and uses that zone as
    /// local zone, because the production code compares local times with <see cref="DateTime"/> values whose
    /// implicit conversion uses the machine's zone.
    /// </summary>
    public void SetLocalTime(DateTime localTime)
    {
        Clock.SetLocalTimeZone(TimeZoneInfo.Local);
        Clock.SetUtcNow(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified), TimeZoneInfo.Local));
    }

    private sealed class TrackedTimer : ITimer
    {
        private readonly ITimer _inner;
        private int _disposed;

        public TrackedTimer(ITimer inner)
        {
            _inner = inner;
        }

        public bool IsDisposed => Volatile.Read(ref _disposed) == 1;

        public bool Change(TimeSpan dueTime, TimeSpan period) => _inner.Change(dueTime, period);

        public void Dispose()
        {
            Interlocked.Exchange(ref _disposed, 1);
            _inner.Dispose();
        }

        public ValueTask DisposeAsync()
        {
            Interlocked.Exchange(ref _disposed, 1);
            return _inner.DisposeAsync();
        }
    }
}
