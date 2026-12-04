using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterWindowsApplicationLifetimeHandler(IEnvironmentExitWrapper environmentExit, IServiceProvider? serviceProvider = null) : IOutboundPortApplicationLifetime
{
    private readonly IEnvironmentExitWrapper _environmentExit = environmentExit;
    private readonly IServiceProvider? _serviceProvider = serviceProvider;

    public void ExitApplication(int exitCode)
    {
        try
        {
            var loggerFactory = _serviceProvider?.GetService(typeof(ILoggerFactory)) as IDisposable;
            loggerFactory?.Dispose();

            if (_serviceProvider is IDisposable disposableProvider)
            {
                disposableProvider.Dispose();
            }
        }
        catch (Exception ex)
        {
            _ = ex;
        }

        _environmentExit.Exit(exitCode);
    }
}
