using System.Diagnostics;

namespace eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

public interface IProcessWrapper
{
    IProcess? Start(ProcessStartInfo info);

    IProcess[] GetProcesses();
}

