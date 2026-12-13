using eBRestarter.Application.RestartCycle.ObjectArchetypes.DTOs;

namespace eBRestarter.Application.RestartCycle.Ports.Inbound;

public interface IInboundPortRestartTaskDisplayStateHandler
{
    RestartTaskDisplayState RetrieveCurrentState();
}
