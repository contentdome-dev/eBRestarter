using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.XUnit.Test.Shared.TestDoubles;

/// <summary>
/// Runs dispatched actions immediately on the calling thread; timers only tick when the test calls <see cref="ManualTimer.Fire"/>.
/// </summary>
internal sealed class ImmediateUiDispatcher : IUiDispatcher
{
    public List<ManualTimer> Timers { get; } = [];

    public bool TryEnqueue(Action action)
    {
        action();
        return true;
    }

    public IUiTimer CreateTimer(TimeSpan interval)
    {
        ManualTimer timer = new(interval);
        Timers.Add(timer);
        return timer;
    }

    internal sealed class ManualTimer : IUiTimer
    {
        public event EventHandler? Tick;

        public ManualTimer(TimeSpan interval)
        {
            Interval = interval;
        }

        public TimeSpan Interval { get; }

        public bool IsRunning { get; private set; }

        public void Start()
        {
            IsRunning = true;
        }

        public void Stop()
        {
            IsRunning = false;
        }

        public void Fire()
        {
            Tick?.Invoke(this, EventArgs.Empty);
        }
    }
}
