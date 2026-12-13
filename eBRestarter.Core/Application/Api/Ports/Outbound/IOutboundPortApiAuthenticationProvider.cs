using eBRestarter.Application.Api.ObjectArchetypes.Enums;

namespace eBRestarter.Application.Api.Ports.Outbound;

public interface IOutboundPortApiAuthenticationProvider
{
    Task<ApiCredentialsCheck> VerifyCredentialsAsync(string username, string apiKey);
}
