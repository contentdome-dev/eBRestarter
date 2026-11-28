using eBRestarter.Core.Application.Api.ObjectArchetypes.Enums;

namespace eBRestarter.Core.Application.Api.Ports.Outbound;

public interface IOutboundPortApiAuthenticationProvider
{
    Task<ApiCredentialsCheck> VerifyCredentialsAsync(string username, string apiKey);
}
