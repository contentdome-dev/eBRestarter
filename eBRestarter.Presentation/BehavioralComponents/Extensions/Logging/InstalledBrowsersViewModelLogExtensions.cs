using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using Microsoft.Extensions.Logging;

namespace eBRestarter.Presentation.BehavioralComponents.Extensions;

internal static partial class InstalledBrowsersViewModelLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Error,
        Message = "Loading the installed browser list failed.")]
    internal static partial void LogLoadBrowsersFailed(this ILogger logger, Exception exception);
}
