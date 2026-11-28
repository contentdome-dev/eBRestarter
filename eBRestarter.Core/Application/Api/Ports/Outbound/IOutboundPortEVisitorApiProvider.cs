using eBRestarter.Core.Application.Api.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.Api.Ports.Outbound;

public interface IOutboundPortEVisitorApiProvider
{
    Task<IpInfoData?> RetrieveIpInfoAsync();

    Task<EarningsData?> RetrieveEarningsAsync(ApiCredentials credentials);
}
