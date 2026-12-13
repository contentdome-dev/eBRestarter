using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;
using System.Diagnostics;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

public sealed partial class ProcessInstanceWrapper : IProcess
{
    private readonly Process _process;

    public ProcessInstanceWrapper(Process process)
    {
        _process = process;
    }


    public int Id
    {
        get { return _process.Id; }
    }

    public int ExitCode
    {
        get { return _process.ExitCode; }
    }

    public bool HasExited
    {
        get { return _process.HasExited; }
    }

    public string ProcessName
    {
        get { return _process.ProcessName; }
    }

    public IntPtr MainWindowHandle
    {
        get { return _process.MainWindowHandle; }
    }

    public StreamReader StandardError
    {
        get { return _process.StandardError; }
    }

    public StreamReader StandardOutput
    {
        get { return _process.StandardOutput; }
    }


    public bool CloseMainWindow()
    {
        return _process.CloseMainWindow();
    }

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

    public bool WaitForExit(int milliseconds)
    {
        return _process.WaitForExit(milliseconds);
    }

    public Task WaitForExitAsync()
    {
        return _process.WaitForExitAsync();
    }

    public Task WaitForExitAsync(CancellationToken cancellationToken)
    {
        return _process.WaitForExitAsync(cancellationToken);
    }
}

