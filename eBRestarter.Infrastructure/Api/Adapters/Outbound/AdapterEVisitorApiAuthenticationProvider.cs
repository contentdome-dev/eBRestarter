using System;
using System.Threading.Tasks;
using eBRestarter.Core.Application.Api.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.Api.Ports.Outbound;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;
using eBRestarter.Infrastructure.Api.BehavioralComponents.Utilities;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

namespace eBRestarter.Infrastructure.Api.Adapters.Outbound;

public sealed class AdapterEVisitorApiAuthenticationProvider : IOutboundPortApiAuthenticationProvider
{
    private const int RequestTimeoutSeconds = 10;

    private readonly IRestClient _restClientPort;


    public AdapterEVisitorApiAuthenticationProvider(IRestClient restClientPort)
    {
        _restClientPort = restClientPort;
    }


    public Task<ApiCredentialsCheck> VerifyCredentialsAsync(string username, string apiKey)
    {
        ArgumentNullException.ThrowIfNull(username);
        ArgumentNullException.ThrowIfNull(apiKey);

        return VerifyCredentialsCoreAsync(username, apiKey);
    }

    private async Task<ApiCredentialsCheck> VerifyCredentialsCoreAsync(string username, string apiKey)
    {
        var request = new ApiRequest
        {
            Url = ApiWebLinks.HourlyEarningsOf(DateOnly.FromDateTime(EVisitorApiClockUtility.Now(TimeProvider.System).DateTime)),
            Username = username,
            Password = apiKey,
            TimeoutSeconds = RequestTimeoutSeconds
        };

        var response = await _restClientPort.ExecuteGetAsync(request).ConfigureAwait(false);

        return response switch
        {
            { IsSuccess: true } => ApiCredentialsCheck.Valid,
            { StatusCode: ResponseCode.HttpRE401 } => ApiCredentialsCheck.InvalidCredentials,
            _ => ApiCredentialsCheck.ConnectionFailed
        };
    }
}
