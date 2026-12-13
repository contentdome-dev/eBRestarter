using System;
using System.Diagnostics;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

public sealed class ProcessWrapper : IProcessWrapper
{

    public IProcess[] GetProcesses() => Wrap(Process.GetProcesses());

    public IProcess[] GetProcessesByName(string processName) => Wrap(Process.GetProcessesByName(processName));

    public IProcess GetProcessById(int processId) => new ProcessInstanceWrapper(Process.GetProcessById(processId));

    public IProcess? Start(ProcessStartInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);

        Process? process = Process.Start(info);
        if (process is null)
        {
            return null;
        }

        return new ProcessInstanceWrapper(process);
    }

    private static IProcess[] Wrap(Process[] processes)
    {
        return Array.ConvertAll(processes, static process => (IProcess)new ProcessInstanceWrapper(process));
    }
}

