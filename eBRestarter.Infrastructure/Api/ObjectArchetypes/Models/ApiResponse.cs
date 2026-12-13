using System.Net;
using eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;

namespace eBRestarter.Infrastructure.Api.ObjectArchetypes.Models;

public sealed class ApiResponse
{
    public bool IsSuccess { get; set; }

    public string? Content { get; set; }

    public HttpStatusCode? HttpStatusCode { get; set; }

    public ApiErrorKind ErrorKind { get; set; }

    public bool IsRateLimitWarning { get; set; }

    public string? ErrorMessage { get; set; }
}

