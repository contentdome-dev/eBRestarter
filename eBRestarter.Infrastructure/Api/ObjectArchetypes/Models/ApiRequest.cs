using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;

namespace eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

public sealed class ApiRequest
{
    public string Url { get; set; } = string.Empty;

    public string? Username { get; set; }

    public string? Password { get; set; }

    public Api.ObjectArchetypes.Enums.HttpMethod Method { get; set; }

    public int TimeoutSeconds { get; set; } = 60;
}

