using System;
using System.Threading.Tasks;

namespace eBRestarter.Core.Application.ComputerRestart.Ports.Inbound;

public interface IInboundPortComputerRestartService
{
    void StartScheduler();

    Task StopSchedulerAsync();
}