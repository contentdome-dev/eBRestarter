using System.Threading;

using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Presentation.BehavioralComponents.Services;

/// <summary>
/// Waiting dialogs are shown in the order they were requested. The dialog is opened on the synchronization context
/// of the caller (the UI thread), so the awaits here must not use <c>ConfigureAwait(false)</c>.
/// </summary>
public sealed class DialogQueueService : IDialogQueue
{
    private readonly SemaphoreSlim _dialogGate = new(1, 1);

    public async Task<TResult> ShowWhenPossibleAsync<TResult>(Func<Task<TResult>> showDialog)
    {
        ArgumentNullException.ThrowIfNull(showDialog);

        await _dialogGate.WaitAsync();

        try
        {
            return await showDialog();
        }
        finally
        {
            _dialogGate.Release();
        }
    }
}
