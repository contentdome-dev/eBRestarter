using System.Diagnostics;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Common.Attributes;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterWindowsApplicationLifetimeHandler(IEnvironmentExitWrapper environmentExit, IServiceProvider? serviceProvider = null) : IOutboundPortApplicationLifetime
{
    private const string ReleaseFailedMessage = "Releasing {0} before the exit failed: {1}";

    private readonly IEnvironmentExitWrapper _environmentExit = environmentExit;
    private readonly IServiceProvider? _serviceProvider = serviceProvider;

    /// <summary>
    /// Flushes the logs, releases the services and ends the process. Each step runs even if the one before failed.
    /// </summary>
    public void ExitApplication(int exitCode)
    {
        ReleaseQuietly(nameof(ILoggerFactory), () => (_serviceProvider?.GetService(typeof(ILoggerFactory)) as IDisposable)?.Dispose());
        ReleaseQuietly(nameof(IServiceProvider), () => (_serviceProvider as IDisposable)?.Dispose());

        _environmentExit.Exit(exitCode);
    }

    [ExceptionBoundary(ExceptionBoundaryKind.DegradationBoundary, Justification = "The process ends right after; a failed release must not keep it alive.")]
    private static void ReleaseQuietly(string serviceName, Action release)
    {
        try
        {
            release();
        }
        catch (Exception exception)
        {
            // The log is closed at this point; the debug output still shows the failure.
            Trace.TraceError(ReleaseFailedMessage, serviceName, exception);
        }
    }
}
