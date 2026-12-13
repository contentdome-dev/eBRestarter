using System.Net;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Api.BehavioralComponents.Extensions;

internal static partial class ApiLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Api.EarningsRetrievalFailed,
        Level = LogLevel.Error,
        Message = "Error retrieving earnings (overall process).")]
    internal static partial void LogEarningsRetrievalFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiResponseParsingFailed,
        Level = LogLevel.Error,
        Message = "Error parsing {DataType}.")]
    internal static partial void LogResponseParsingFailed(this ILogger logger, Exception exception, string dataType);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiRequestFailed,
        Level = LogLevel.Error,
        Message = "Error during synchronous API invocation: {Url}")]
    internal static partial void LogSynchronousInvocationFailed(this ILogger logger, Exception exception, string url);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiAsyncRequestFailed,
        Level = LogLevel.Error,
        Message = "Error during asynchronous API invocation: {Url}")]
    internal static partial void LogAsynchronousInvocationFailed(this ILogger logger, Exception exception, string url);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiRateLimited,
        Level = LogLevel.Warning,
        Message = "Outbound API rate limit exceeded or queue full for {Url}")]
    internal static partial void LogRateLimitExceeded(this ILogger logger, string url);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiResponsePayloadTooLarge,
        Level = LogLevel.Warning,
        Message = "Response payload for {Url} exceeds allowed limit: {Bytes} bytes")]
    internal static partial void LogResponsePayloadTooLarge(this ILogger logger, string url, long bytes);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiRequestTimedOut,
        Level = LogLevel.Warning,
        Message = "API error: local timeout at {Resource}")]
    internal static partial void LogRequestTimedOut(this ILogger logger, string? resource);

    [LoggerMessage(
        EventId = LogEventIds.Api.ApiErrorResponse,
        Level = LogLevel.Warning,
        Message = "API error: {StatusCode} - {ErrorMessage}")]
    internal static partial void LogApiErrorResponse(this ILogger logger, HttpStatusCode statusCode, string? errorMessage);
}
