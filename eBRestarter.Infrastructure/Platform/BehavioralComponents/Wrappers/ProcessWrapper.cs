using System;
using System.Diagnostics;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

public sealed class ProcessWrapper : IProcessWrapper
{

    public IProcess[] GetProcesses()
    {
        var processes = Process.GetProcesses();

        return Array.ConvertAll(processes, static process => (IProcess)new ProcessInstanceWrapper(process));
    }

    public IProcess? Start(ProcessStartInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);

        var process = Process.Start(info);

        return process is not null ? new ProcessInstanceWrapper(process) : null;
    }
}

