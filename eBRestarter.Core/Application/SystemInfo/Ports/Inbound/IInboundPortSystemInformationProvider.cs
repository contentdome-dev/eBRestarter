using System.Threading.Tasks;
using eBRestarter.Core.Application.SystemInfo.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.SystemInfo.Ports.Inbound;

public interface IInboundPortSystemInformationProvider
{
    Task<SystemInformationResponse> RetrieveAsync();
}
