using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;

public interface IProcess : IDisposable
{
    StreamReader StandardOutput { get; }

    StreamReader StandardError { get; }

    int Id { get; }

    string ProcessName { get; }

    IntPtr MainWindowHandle { get; }

    /// <summary>Throws <see cref="InvalidOperationException"/> if no process is associated with this object.</summary>
    bool HasExited { get; }

    /// <summary>Throws <see cref="InvalidOperationException"/> if the process has not exited yet.</summary>
    int ExitCode { get; }

    /// <summary>
    /// Sends a close message to the main window; <see langword="false"/> if the process has no main window or
    /// the message could not be sent.
    /// </summary>
    bool CloseMainWindow();

    /// <summary>
    /// Terminates the process, with <paramref name="entireProcessTree"/> also all of its child processes.
    /// Throws <see cref="InvalidOperationException"/> if the process has already exited and
    /// <see cref="System.ComponentModel.Win32Exception"/> if it cannot be terminated.
    /// </summary>
    void Kill(bool entireProcessTree);

    void WaitForExit();

    bool WaitForExit(int milliseconds);

    Task WaitForExitAsync();

    Task WaitForExitAsync(CancellationToken cancellationToken);
}

