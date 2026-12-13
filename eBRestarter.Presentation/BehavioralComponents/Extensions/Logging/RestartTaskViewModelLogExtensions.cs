using Microsoft.Extensions.Logging;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Presentation.BehavioralComponents.Extensions;

internal static partial class RestartTaskViewModelLogExtensions
{
    [LoggerMessage(
        EventId = LogEventIds.Browser.BrowserProfileDiscoveryFailed,
        Level = LogLevel.Error,
        Message = "Refreshing the list of installed browsers failed.")]
    internal static partial void LogInstalledBrowsersRefreshFailed(this ILogger logger, Exception exception);
}
