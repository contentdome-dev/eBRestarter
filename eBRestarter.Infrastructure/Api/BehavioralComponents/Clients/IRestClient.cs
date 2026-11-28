using eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

namespace eBRestarter.Infrastructure.Api.BehavioralComponents.Clients;

public interface IRestClient
{
    Task<ApiResponse> ExecuteGetAsync(ApiRequest request, CancellationToken cancellationToken = default);

    ApiResponse ExecuteGet(ApiRequest request);
}

