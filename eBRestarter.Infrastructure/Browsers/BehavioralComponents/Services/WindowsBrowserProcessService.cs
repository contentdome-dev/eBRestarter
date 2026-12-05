using System.ComponentModel;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

namespace eBRestarter.Infrastructure.Browsers.BehavioralComponents.Services;

/// <summary>
/// Identifies browser processes by the profile directory in their command line (WMI <c>Win32_Process</c>),
/// so that only the eBRestarter browser instance is closed and the user's own browser windows stay open.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsBrowserProcessService(
    ILogger<WindowsBrowserProcessService> logger,
    IProcessWrapper processWrapper,
    IWmiQueryWrapper wmiQuery,
    TimeProvider timeProvider) : IBrowserProcessService
{
    private const string CommandLineProperty = "CommandLine";
    private const string ProcessIdProperty = "ProcessId";
    private const string QueryPattern = "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = '{0}'";

    private static readonly string[] QueriedProperties = [ProcessIdProperty, CommandLineProperty];

    // Kill only starts the termination; the cleanup checks right afterwards whether the browser still runs.
    private static readonly TimeSpan TerminationWaitTime = TimeSpan.FromSeconds(5);

    private readonly ILogger<WindowsBrowserProcessService> _logger = logger;
    private readonly IProcessWrapper _processWrapper = processWrapper;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly IWmiQueryWrapper _wmiQuery = wmiQuery;

    public IReadOnlyList<int>? FindProfileProcesses(string executableName, string profileDirectory)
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
            return _wmiQuery.Query(query, QueriedProperties)
                .Where(process => process[CommandLineProperty] is string commandLine
                    && NamesProfile(commandLine, normalizedProfile))
                .Select(process => Convert.ToInt32(process[ProcessIdProperty], CultureInfo.InvariantCulture))
                .ToList();
        }
        catch (Exception exception) when (exception is ManagementException or COMException or UnauthorizedAccessException)
        {
            LogProcessQueryFailed(exception, executableName);
            return null;
        }
    }

    public async Task CloseAsync(IReadOnlyList<int> processIds, TimeSpan gracePeriod, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(processIds);

        List<IProcess> processes = [];
        foreach (int processId in processIds)
        {
            try
            {
                processes.Add(_processWrapper.GetProcessById(processId));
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

            using var gracePeriodCts = new CancellationTokenSource(gracePeriod, _timeProvider);
            using var graceCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, gracePeriodCts.Token);

            try
            {
                await Task.WhenAll(processes.Select(process => process.WaitForExitAsync(graceCts.Token))).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Grace period elapsed - the remaining processes are terminated below.
            }

            List<IProcess> terminated = [.. processes.Where(TryKill)];

            await WaitForTerminationAsync(terminated, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    /// <summary>
    /// True when the command line names the profile folder itself: the path has to end at a quote, a space, a path
    /// separator or the end of the line, so the profile "…\Chrome" does not match "…\Chrome2".
    /// </summary>
    private static bool NamesProfile(string commandLine, string normalizedProfile)
    {
        int index = commandLine.IndexOf(normalizedProfile, StringComparison.OrdinalIgnoreCase);

        while (index >= 0)
        {
            int end = index + normalizedProfile.Length;

            if (end == commandLine.Length || IsEndOfPath(commandLine[end]))
            {
                return true;
            }

            index = commandLine.IndexOf(normalizedProfile, index + 1, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static bool IsEndOfPath(char character) =>
        character is '"' or '\'' || char.IsWhiteSpace(character)
        || character == Path.DirectorySeparatorChar || character == Path.AltDirectorySeparatorChar;

    private bool IsAnyProcessRunning(string processName)
    {
        var processes = _processWrapper.GetProcessesByName(processName);
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }

    private void TryRequestClose(IProcess process)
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

    /// <returns><see langword="true"/> if the process was told to terminate.</returns>
    private bool TryKill(IProcess process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                LogForceTerminated(process.Id);

                return true;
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

        return false;
    }

    private async Task WaitForTerminationAsync(List<IProcess> terminated, CancellationToken cancellationToken)
    {
        using var waitCts = new CancellationTokenSource(TerminationWaitTime, _timeProvider);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, waitCts.Token);

        try
        {
            await Task.WhenAll(terminated.Select(process => process.WaitForExitAsync(linkedCts.Token))).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Still ending after the wait: the caller's check finds it running and reports it.
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            // A process that cannot be waited for is left to the caller's check as well.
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
