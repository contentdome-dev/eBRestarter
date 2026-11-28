using eBRestarter.Core.Application.RestartCycle.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.RestartCycle.Ports.Inbound;

public interface IInboundPortRestartTaskDisplayStateHandler
{
    RestartTaskDisplayState RetrieveCurrentState();
}
