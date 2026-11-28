using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;

/// <summary>
/// Identifies browser processes by the profile directory in their command line (WMI <c>Win32_Process</c>),
/// so that only the eBRestarter browser instance is closed and the user's own browser windows stay open.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsBrowserProcessManager(ILogger<WindowsBrowserProcessManager> logger) : IBrowserProcessManager
{
    private const string CommandLineProperty = "CommandLine";
    private const string ProcessIdProperty = "ProcessId";
    private const string QueryPattern = "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = '{0}'";

    private readonly ILogger<WindowsBrowserProcessManager> _logger = logger;

    public IReadOnlyList<int> FindProfileProcesses(string executableName, string profileDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executableName);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileDirectory);

        // Cheap pre-check: the WMI query is only worth it if any process of this browser runs at all.
        if (!IsAnyProcessRunning(Path.GetFileNameWithoutExtension(executableName)))
        {
            return [];
        }

        string query = string.Format(CultureInfo.InvariantCulture, QueryPattern, executableName.Replace("'", "''", StringComparison.Ordinal));
        string normalizedProfile = Path.TrimEndingDirectorySeparator(profileDirectory);

        try
        {
            using var searcher = new ManagementObjectSearcher(query);
            using var results = searcher.Get();

            List<int> processIds = [];
            foreach (ManagementBaseObject process in results)
            {
                using (process)
                {
                    if (process[CommandLineProperty] is string commandLine
                        && commandLine.Contains(normalizedProfile, StringComparison.OrdinalIgnoreCase))
                    {
                        processIds.Add(Convert.ToInt32(process[ProcessIdProperty], CultureInfo.InvariantCulture));
                    }
                }
            }

            return processIds;
        }
        catch (Exception exception) when (exception is ManagementException or COMException or UnauthorizedAccessException)
        {
            LogProcessQueryFailed(exception, executableName);
            return [];
        }
    }

    public async Task CloseAsync(IReadOnlyList<int> processIds, TimeSpan gracePeriod, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(processIds);

        List<Process> processes = [];
        foreach (int processId in processIds)
        {
            try
            {
                processes.Add(Process.GetProcessById(processId));
            }
            catch (ArgumentException)
            {
                // The process has already exited.
            }
        }

        try
        {
            foreach (var process in processes)
            {
                TryRequestClose(process);
            }

            using var graceCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            graceCts.CancelAfter(gracePeriod);

            try
            {
                await Task.WhenAll(processes.Select(process => process.WaitForExitAsync(graceCts.Token))).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Grace period elapsed - the remaining processes are terminated below.
            }

            foreach (var process in processes)
            {
                TryKill(process);
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    private static bool IsAnyProcessRunning(string processName)
    {
        var processes = Process.GetProcessesByName(processName);
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }

    private void TryRequestClose(Process process)
    {
        try
        {
            if (!process.HasExited && process.CloseMainWindow())
            {
                LogCloseRequested(process.Id);
            }
        }
        catch (InvalidOperationException)
        {
            // The process exited in the meantime.
        }
    }

    private void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                LogForceTerminated(process.Id);
            }
        }
        catch (InvalidOperationException)
        {
            // The process exited in the meantime.
        }
        catch (Win32Exception exception)
        {
            LogTerminationFailed(exception, process.Id);
        }
    }

    [LoggerMessage(EventId = LogEventIds.Browser.BrowserCloseRequested, Level = LogLevel.Debug,
        Message = "Requested browser process {ProcessId} to close its main window.")]
    private partial void LogCloseRequested(int processId);

    [LoggerMessage(EventId = LogEventIds.Browser.BrowserForceTerminated, Level = LogLevel.Information,
        Message = "Browser process {ProcessId} did not close within the grace period and was terminated.")]
    private partial void LogForceTerminated(int processId);

    [LoggerMessage(EventId = LogEventIds.Browser.BrowserTerminationFailed, Level = LogLevel.Warning,
        Message = "Terminating browser process {ProcessId} failed.")]
    private partial void LogTerminationFailed(Exception exception, int processId);

    [LoggerMessage(EventId = LogEventIds.Browser.BrowserProcessQueryFailed, Level = LogLevel.Warning,
        Message = "Querying the command lines of {ExecutableName} processes failed.")]
    private partial void LogProcessQueryFailed(Exception exception, string executableName);
}
