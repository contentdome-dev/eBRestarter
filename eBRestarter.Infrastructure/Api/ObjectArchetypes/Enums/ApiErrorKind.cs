namespace eBRestarter.Infrastructure.Api.ObjectArchetypes.Enums;

public enum ApiErrorKind
{
    None,
    HttpError,
    Timeout,
    ConnectionFailed,
    RateLimited,
    PayloadTooLarge,
    UnexpectedError,
}
