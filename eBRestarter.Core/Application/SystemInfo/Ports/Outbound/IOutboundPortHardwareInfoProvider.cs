using eBRestarter.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.Application.SystemInfo.Ports.Outbound;

public interface IOutboundPortHardwareInfoProvider
{
    Task<HardwareInfo> RetrieveHardwareInfoAsync();
}


