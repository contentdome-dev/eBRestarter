namespace eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;

public enum ResponseCode
{
    GeneralExceptionError = -3,

    Error = -1,

    None = 0,

    Success = 1,

    RequestLimit = 10,

    HttpRE401 = 401,

    NoConnectionToServer = 404,

    /// <summary>HTTP 404 Not Found. The value 404 already belongs to <see cref="NoConnectionToServer"/>.</summary>
    NotFound = 1404,

    HTTPTimeout = 408,

    HttpRE429 = 429,

    InternalServerError = 500,

    HttpRE500 = 501,

    HttpRE200 = 502
}
