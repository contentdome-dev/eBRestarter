using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace eBRestarter.Desktop.WinUI3;

/// <summary>
/// Entry point. Only one instance may run: a second one would restart the same browser profile on its own timer,
/// schedule the computer restart a second time and overwrite the settings of the first one.
/// </summary>
/// <remarks>
/// A second start (for example the desktop icon while the autostart instance runs) hands its activation to the
/// running instance, which shows its window, and then ends.
/// </remarks>
public static partial class Program
{
    private const string MainInstanceKey = "eBRestarter.MainInstance";
    private static readonly TimeSpan RedirectTimeout = TimeSpan.FromSeconds(10);

    [STAThread]
    private static int Main()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        AppInstance mainInstance = AppInstance.FindOrRegisterForKey(MainInstanceKey);

        if (mainInstance.IsCurrent is false)
        {
            RedirectToMainInstance(mainInstance);
            return 0;
        }

        mainInstance.Activated += OnActivatedByAnotherStart;

        Microsoft.UI.Xaml.Application.Start(callbackParams =>
        {
            DispatcherQueueSynchronizationContext context = new(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });

        return 0;
    }

    private static void RedirectToMainInstance(AppInstance mainInstance)
    {
        // This process received the user's click, so it may pass the right to take the foreground on.
        AllowSetForegroundWindow(mainInstance.ProcessId);

        AppActivationArguments activation = AppInstance.GetCurrent().GetActivatedEventArgs();

        try
        {
            // The redirect runs on a pool thread; waiting on this STA thread pumps COM messages meanwhile.
            Task redirectTask = Task.Run(() => mainInstance.RedirectActivationToAsync(activation).AsTask());
            redirectTask.Wait(RedirectTimeout);
        }
        catch (AggregateException)
        {
            // The running instance may be ending at this moment; this start has nothing more to do either way.
        }
    }

    private static void OnActivatedByAnotherStart(object? sender, AppActivationArguments args)
    {
        App.BringMainWindowToFront();
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(uint processId);
}
