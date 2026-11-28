namespace eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

/// <summary>
/// Access to the UI thread without depending on a UI framework.
/// </summary>
public interface IUiDispatcher
{
    /// <summary>Runs <paramref name="action"/> on the UI thread.</summary>
    bool TryEnqueue(Action action);

    /// <summary>Creates a stopped timer whose <see cref="IUiTimer.Tick"/> is raised on the UI thread.</summary>
    IUiTimer CreateTimer(TimeSpan interval);
}

