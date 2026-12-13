using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;
using System.Diagnostics;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

public sealed class ProcessWrapper : IProcessWrapper
{

    public IProcess[] GetProcesses()
    {
        return Wrap(Process.GetProcesses());
    }

    public IProcess[] GetProcessesByName(string processName)
    {
        return Wrap(Process.GetProcessesByName(processName));
    }

    public IProcess GetProcessById(int processId)
    {
        return new ProcessInstanceWrapper(Process.GetProcessById(processId));
    }

    public IProcess? Start(ProcessStartInfo processStartInfo)
    {
        ArgumentNullException.ThrowIfNull(processStartInfo);

        Process? process = Process.Start(processStartInfo);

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

