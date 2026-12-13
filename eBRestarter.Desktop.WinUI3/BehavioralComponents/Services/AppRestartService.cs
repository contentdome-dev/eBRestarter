using Microsoft.Extensions.Logging;
using Microsoft.Windows.AppLifecycle;
using Windows.ApplicationModel.Core;
using eBRestarter.Desktop.WinUI3.BehavioralComponents.Extensions;
using eBRestarter.Presentation.BehavioralComponents.Services.Interfaces;

namespace eBRestarter.Desktop.WinUI3.BehavioralComponents.Services;

public sealed class AppRestartService : IAppRestarter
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

        _logger.LogRestartRefused(reason);

        return false;
    }

}
