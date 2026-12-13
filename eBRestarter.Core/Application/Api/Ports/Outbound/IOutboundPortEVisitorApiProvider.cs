using eBRestarter.Application.Api.ObjectArchetypes.DTOs;

namespace eBRestarter.Application.Api.Ports.Outbound;

public interface IOutboundPortEVisitorApiProvider
{
    Task<IpInfoData?> RetrieveIpInfoAsync();

    Task<EarningsData?> RetrieveEarningsAsync(ApiCredentials credentials);
}
