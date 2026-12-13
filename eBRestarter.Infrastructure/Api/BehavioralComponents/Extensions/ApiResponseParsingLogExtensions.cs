using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Api.BehavioralComponents.Extensions;

internal static partial class ApiResponseParsingLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Api.ApiResponseParsingFailed,
        Level = LogLevel.Warning,
        Message = "Parsing the eBesucher API response in {ParseOperation} failed; falling back to default values.")]
    internal static partial void LogApiResponseParsingFailed(this ILogger logger, Exception exception, string parseOperation);
}
