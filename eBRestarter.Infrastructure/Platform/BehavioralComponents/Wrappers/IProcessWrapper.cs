using System.Diagnostics;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

public interface IProcessWrapper
{
    IProcess? Start(ProcessStartInfo info);

    IProcess[] GetProcesses();

    /// <summary>The running processes with this name (the file name of the executable without extension).</summary>
    IProcess[] GetProcessesByName(string processName);

    /// <summary>Throws <see cref="ArgumentException"/> if no process with <paramref name="processId"/> is running.</summary>
    IProcess GetProcessById(int processId);
}

