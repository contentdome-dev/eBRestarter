namespace eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

/// <summary>
/// Shows one dialog at a time. WinUI crashes the app if a second content dialog opens, so further dialogs wait
/// until the open one is closed.
/// </summary>
public interface IDialogQueue
{
    /// <summary>
    /// Runs <paramref name="showDialog"/> as soon as no other dialog of this queue is open, and returns its result.
    /// </summary>
    Task<TResult> ShowWhenPossibleAsync<TResult>(Func<Task<TResult>> showDialog);
}
