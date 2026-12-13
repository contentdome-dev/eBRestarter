namespace eBRestarter.Application.ComputerRestart.Ports.Inbound;

public interface IInboundPortComputerRestartService
{
    void StartScheduler();

    Task StopSchedulerAsync();
}