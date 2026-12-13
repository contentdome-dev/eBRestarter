using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

public sealed partial class ProcessInstanceWrapper
    : IProcess
{
    private readonly Process _process;

    public ProcessInstanceWrapper(Process process)
    {
        _process = process;
    }


    public int Id => _process.Id;

    public int ExitCode => _process.ExitCode;

    public bool HasExited => _process.HasExited;

    public string ProcessName => _process.ProcessName;

    public IntPtr MainWindowHandle => _process.MainWindowHandle;

    public StreamReader StandardError => _process.StandardError;

    public StreamReader StandardOutput => _process.StandardOutput;


    public bool CloseMainWindow() => _process.CloseMainWindow();

    public void Dispose()
    {
        _process.Dispose();
    }

    public void Kill(bool entireProcessTree)
    {
        _process.Kill(entireProcessTree);
    }

    public void WaitForExit()
    {
        _process.WaitForExit();
    }

    public bool WaitForExit(int milliseconds) => _process.WaitForExit(milliseconds);

    public Task WaitForExitAsync() => _process.WaitForExitAsync();

    public Task WaitForExitAsync(CancellationToken cancellationToken) => _process.WaitForExitAsync(cancellationToken);
}

