using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;
using Microsoft.UI.Dispatching;
using System;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

/// <summary>
/// <see cref="IUiDispatcher"/> on top of the WinUI <see cref="DispatcherQueue"/> of the UI thread.
/// </summary>
public sealed class UiDispatcherService : IUiDispatcher
{
    private readonly DispatcherQueue _dispatcherQueue;

    public UiDispatcherService()
    {
        DispatcherQueue? dispatcherQueue = DispatcherQueue.GetForCurrentThread();

        if (dispatcherQueue is null)
        {
            dispatcherQueue = App.AppDispatcherQueue;
        }

        if (dispatcherQueue is null)
        {
            throw new InvalidOperationException($"{nameof(UiDispatcherService)} must be created on the UI thread.");
        }

        _dispatcherQueue = dispatcherQueue;
    }

    public bool TryEnqueue(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return _dispatcherQueue.TryEnqueue(new DispatcherQueueHandler(action));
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
            _timer.Tick += OnTimerTick;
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

        private void OnTimerTick(DispatcherQueueTimer sender, object args)
        {
            Tick?.Invoke(this, EventArgs.Empty);
        }
    }
}
