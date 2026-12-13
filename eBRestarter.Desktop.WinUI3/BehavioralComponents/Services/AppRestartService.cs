using Microsoft.Extensions.Logging;
using Microsoft.Windows.AppLifecycle;
using Windows.ApplicationModel.Core;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed partial class AppRestartService : IAppRestarter
{
    private readonly ILogger<AppRestartService> _logger;

    public AppRestartService(ILogger<AppRestartService> logger)
    {
        _logger = logger;
    }

    public bool TryRestart()
    {
        // On success Windows ends this process, so the call only returns when the restart was refused.
        AppRestartFailureReason reason = AppInstance.Restart(string.Empty);

        LogRestartRefused(reason);

        return false;
    }

    [LoggerMessage(EventId = LogEventIds.UserInterface.AppRestartRefused, Level = LogLevel.Warning,
        Message = "Windows refused to restart eBRestarter: {Reason}.")]
    private partial void LogRestartRefused(AppRestartFailureReason reason);
}
