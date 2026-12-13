using eBRestarter.Application.Common.Attributes;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers.Interfaces;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed class AdapterWindowsApplicationLifetimeHandler : IOutboundPortApplicationLifetime
{
    private const string ReleaseFailedMessage = "Releasing {0} before the exit failed: {1}";

    private readonly IEnvironmentExitWrapper _environmentExit;
    private readonly IServiceProvider? _serviceProvider;

    public AdapterWindowsApplicationLifetimeHandler(IEnvironmentExitWrapper environmentExit, IServiceProvider? serviceProvider = null)
    {
        _environmentExit = environmentExit;
        _serviceProvider = serviceProvider;
    }

    /// <summary>
    /// Flushes the logs, releases the services and ends the process. Each step runs even if the one before failed.
    /// </summary>
    public void ExitApplication(int exitCode)
    {
        FlushLogsQuietly();
        DisposeServiceProviderQuietly();

        _environmentExit.Exit(exitCode);
    }

    [ExceptionBoundary(ExceptionBoundaryKind.DegradationBoundary, Justification = "The process ends right after; a failed release must not keep it alive.")]
    private void FlushLogsQuietly()
    {
        try
        {
            if (_serviceProvider?.GetService(typeof(ILoggerFactory)) is IDisposable loggerFactory)
            {
                loggerFactory.Dispose();
            }
        }
        catch (Exception exception)
        {
            // The log is closed at this point; the debug output still shows the failure.
            Trace.TraceError(ReleaseFailedMessage, nameof(ILoggerFactory), exception);
        }
    }

    [ExceptionBoundary(ExceptionBoundaryKind.DegradationBoundary, Justification = "The process ends right after; a failed release must not keep it alive.")]
    private void DisposeServiceProviderQuietly()
    {
        try
        {
            if (_serviceProvider is IDisposable disposableProvider)
            {
                disposableProvider.Dispose();
            }
        }
        catch (Exception exception)
        {
            // The log is closed at this point; the debug output still shows the failure.
            Trace.TraceError(ReleaseFailedMessage, nameof(IServiceProvider), exception);
        }
    }
}
