using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.Application.SystemInfo.Ports.Inbound;

public interface IInboundPortSystemInformationProvider
{
    Task<SystemInformationResponse> RetrieveAsync();
}
