using eBRestarter.Core.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.SystemInfo.Ports.Outbound;

public interface IOutboundPortHardwareInfoProvider
{
    Task<HardwareInfo> RetrieveHardwareInfoAsync();
}


