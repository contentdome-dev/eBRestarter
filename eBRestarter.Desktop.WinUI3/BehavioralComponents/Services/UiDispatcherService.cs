using System;
using Microsoft.UI.Dispatching;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

/// <summary>
/// <see cref="IUiDispatcher"/> on top of the WinUI <see cref="DispatcherQueue"/> of the UI thread.
/// </summary>
public sealed class UiDispatcherService : IUiDispatcher
{
    private readonly DispatcherQueue _dispatcherQueue;

    public UiDispatcherService()
    {
        DispatcherQueue? queue = DispatcherQueue.GetForCurrentThread() ?? App.AppDispatcherQueue;
        if (queue is null)
        {
            throw new InvalidOperationException($"{nameof(UiDispatcherService)} must be created on the UI thread.");
        }

        _dispatcherQueue = queue;
    }

    public bool TryEnqueue(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return _dispatcherQueue.TryEnqueue(() => action());
    }

    public IUiTimer CreateTimer(TimeSpan interval)
    {
        DispatcherQueueTimer timer = _dispatcherQueue.CreateTimer();
        timer.Interval = interval;
        timer.IsRepeating = true;
        return new DispatcherQueueUiTimer(timer);
    }

    private sealed class DispatcherQueueUiTimer : IUiTimer
    {
        private readonly DispatcherQueueTimer _timer;

        public DispatcherQueueUiTimer(DispatcherQueueTimer timer)
        {
            _timer = timer;
            _timer.Tick += (_, _) => Tick?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler? Tick;

        public void Start()
        {
            _timer.Start();
        }

        public void Stop()
        {
            _timer.Stop();
        }
    }
}
