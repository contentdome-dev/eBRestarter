using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Core.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed partial class AdapterWindowsProcessControlWrapper(
    ILogger<AdapterWindowsProcessControlWrapper> logger,
    IProcessWrapper processWrapper)
    : IOutboundPortOsProcessControl
{

    private const string ExplorerExeFileName = "explorer.exe";
    private const string ExplorerProcessName = "explorer";
    private const string IdleProcessName = "Idle";
    private const string MsiExecExeFileName = "msiexec.exe";
    private const string MsiInstallArgumentsPattern = "/i \"{0}\"";
    private const string PostMessageWEntryPoint = "PostMessageW";
    private const string ShutdownExeFileName = "shutdown.exe";
    private const int ShutdownCommandTimeoutMilliseconds = 10000;
    private const string ShutdownRebootForceArguments = "/r /f /t 0";
    private const string SystemProcessName = "System";
    private const string User32DllName = "user32.dll";
    private const uint WmClose = 0x0010;


    private readonly ILogger<AdapterWindowsProcessControlWrapper> _logger = logger;
    private readonly IProcessWrapper _processWrapper = processWrapper;

    private static readonly CompositeFormat MsiInstallArgumentsCompositeFormat = CompositeFormat.Parse(MsiInstallArgumentsPattern);


    public async Task CloseAllOpenProgramsAsync(int timeoutMilliseconds)
    {
        var processes = _processWrapper.GetProcesses();

        List<Task> pendingTasks = [];
        List<IProcess> processesToDispose = [];

        using var currentProcess = Process.GetCurrentProcess();
        string currentProcessName = currentProcess.ProcessName;

        foreach (var process in processes)
        {
            if (ShouldIgnoreProcess(process, currentProcessName))
            {
                process.Dispose();
                continue;
            }

            TryCloseProcess(process, pendingTasks, processesToDispose);
        }

        if (pendingTasks.Count > 0)
        {
            await WaitForProcessesToCloseAsync(pendingTasks, processesToDispose, timeoutMilliseconds).ConfigureAwait(false);
        }
    }

    public void OpenDirectoryInFileBrowser(string folderPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);

        try
        {
            string args = $"\"{folderPath}\"";

            var windowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var explorerPath = Path.Combine(windowsFolder, ExplorerExeFileName);

            _processWrapper.Start(new ProcessStartInfo
            {
                FileName = explorerPath,
                Arguments = args,
                UseShellExecute = true
            });

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug(LogEventIds.OperatingSystem.ExplorerOpened, "Explorer opened in: {Path}", folderPath);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.OperatingSystem.ExplorerOpenFailed, exception, "Error opening Explorer: {Path}", folderPath);
        }
    }

    public bool OpenUrlInBrowser(string exeFilePath, string arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exeFilePath);

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exeFilePath,
                Arguments = arguments,
                UseShellExecute = true
            };

            _processWrapper.Start(startInfo);

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug(
                    LogEventIds.OperatingSystem.ProcessStarted,
                    "Executable started: {Path} with arguments: {Args}",
                    exeFilePath,
                    LogRedaction.MaskUrlUserSegment(arguments));
            }

            return true;
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.OperatingSystem.ProcessStartFailed, exception, "Error starting the EXE: {Path}", exeFilePath);

            return false;
        }
    }

    public void RunInstaller(string installerPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installerPath);

        string systemFolder = Environment.GetFolderPath(Environment.SpecialFolder.System);
        string msiExecPath = Path.Combine(systemFolder, MsiExecExeFileName);

        var startInfo = new ProcessStartInfo
        {
            FileName = msiExecPath,
            Arguments = string.Format(CultureInfo.InvariantCulture, MsiInstallArgumentsCompositeFormat, installerPath),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        try
        {
            using var process = _processWrapper.Start(startInfo);

            if (process is null)
            {
                if (_logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.LogWarning(LogEventIds.OperatingSystem.InstallerNotStarted, "MSI process could not be started (null): {Path}", installerPath);
                }

                return;
            }

            string error = process.StandardError.ReadToEnd();
            string output = process.StandardOutput.ReadToEnd();

            process.WaitForExit();

            if (!string.IsNullOrWhiteSpace(error) && _logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning(LogEventIds.OperatingSystem.InstallerOutputReceived, "MSI Installer error output: {Error}", error);
            }

            if (!string.IsNullOrWhiteSpace(output) && _logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug(LogEventIds.OperatingSystem.InstallerOutputReceived, "MSI Installer output: {Output}", output);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.OperatingSystem.InstallerStartFailed, exception, "Error starting the MSI installer: {Path}", installerPath);
        }
    }

    public bool ShutdownComputer()
    {
        try
        {
            _logger.LogInformation(LogEventIds.OperatingSystem.ProcessShutdownRequested, "Shutting down computer (Restart)...");

            string systemFolder = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string shutdownPath = Path.Combine(systemFolder, ShutdownExeFileName);

            using var process = _processWrapper.Start(new ProcessStartInfo(shutdownPath, ShutdownRebootForceArguments) { UseShellExecute = true });

            // shutdown.exe ends at once; its exit code tells whether Windows accepted the restart.
            int? exitCode = process is not null && process.WaitForExit(ShutdownCommandTimeoutMilliseconds) ? process.ExitCode : null;

            if (exitCode == 0)
            {
                return true;
            }

            LogShutdownRejected(exitCode);

            return false;
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.OperatingSystem.ProcessShutdownFailed, exception, "Error attempting to shut down the computer.");

            return false;
        }
    }

    public void StartExecutable(string exeFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exeFilePath);

        try
        {
            _processWrapper.Start(new ProcessStartInfo
            {
                FileName = exeFilePath,
                UseShellExecute = true
            });

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug(LogEventIds.OperatingSystem.ProcessStarted, "Executable started: {Path}", exeFilePath);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.OperatingSystem.ProcessStartFailed, exception, "Error starting the EXE: {Path}", exeFilePath);
        }
    }

    public Task<int?> StartExecutableAsync(string exeFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exeFilePath);

        return StartExecutableCoreAsync(exeFilePath);
    }

    private async Task<int?> StartExecutableCoreAsync(string exeFilePath)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exeFilePath,
                UseShellExecute = true
            };

            using var process = _processWrapper.Start(startInfo);

            if (process is not null)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    _logger.LogDebug(LogEventIds.OperatingSystem.ProcessStarted, "Executable started and waiting for termination: {Path}", exeFilePath);
                }

                await process.WaitForExitAsync().ConfigureAwait(false);

                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    _logger.LogDebug(LogEventIds.OperatingSystem.ProcessTerminated, "Executable was terminated with exit code {ExitCode}: {Path}", process.ExitCode, exeFilePath);
                }

                return process.ExitCode;
            }

            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning(LogEventIds.OperatingSystem.InstallerNotStarted, "Process could not be started (received null): {Path}", exeFilePath);
            }

            return null;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"Error starting/waiting for the EXE: {exeFilePath}", exception);
        }
    }

    [LibraryImport(User32DllName, EntryPoint = PostMessageWEntryPoint, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    private static bool ShouldIgnoreProcess(IProcess process, string currentProcessName)
    {
        return process.ProcessName == SystemProcessName
               || process.ProcessName == IdleProcessName
               || process.ProcessName.Equals(ExplorerProcessName, StringComparison.OrdinalIgnoreCase)
               || process.ProcessName.Equals(currentProcessName, StringComparison.OrdinalIgnoreCase);
    }

    private void TryCloseProcess(IProcess process, List<Task> pendingTasks, List<IProcess> processesToDispose)
    {
        try
        {
            if (process.MainWindowHandle != IntPtr.Zero)
            {
                PostMessage(process.MainWindowHandle, WmClose, IntPtr.Zero, IntPtr.Zero);
                pendingTasks.Add(WaitForExitOrSkipAsync(process));
                processesToDispose.Add(process);
            }
            else
            {
                process.Dispose();
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(LogEventIds.OperatingSystem.ProcessCloseRequestFailed, exception, "Error sending WM_CLOSE to process {Name}", process.ProcessName);
            process.Dispose();
        }
    }

    // Waiting fails at once for a program that runs with higher rights (its handle cannot be opened). Such a failure
    // must not end the whole wait, or the restart would never be dispatched; the forced restart closes the program anyway.
    private async Task WaitForExitOrSkipAsync(IProcess process)
    {
        // Read before waiting: after a timeout the process object is disposed while this wait may still run.
        string processName = process.ProcessName;

        try
        {
            await process.WaitForExitAsync().ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            LogProcessExitWaitFailed(exception, processName);
        }
    }

    private async Task WaitForProcessesToCloseAsync(List<Task> pendingTasks, List<IProcess> processesToDispose, int timeoutMilliseconds)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug(LogEventIds.OperatingSystem.ProcessCloseRequestFailed, "Waiting for the closure of {Count} programs (Timeout: {Timeout}ms)...", pendingTasks.Count, timeoutMilliseconds);
        }

        try
        {
            await Task.WhenAll(pendingTasks).WaitAsync(TimeSpan.FromMilliseconds(timeoutMilliseconds)).ConfigureAwait(false);

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug(LogEventIds.OperatingSystem.ProcessesClosedGracefully, "All programs were successfully closed gracefully.");
            }
        }
        catch (TimeoutException exception)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning(LogEventIds.OperatingSystem.ProcessCloseTimeout, exception, "Timeout reached while waiting for programs to terminate.");
            }
        }
        finally
        {
            foreach (var process in processesToDispose)
            {
                process.Dispose();
            }
        }
    }

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessExitWaitFailed, Level = LogLevel.Warning,
        Message = "Could not wait for {Name} to close; the restart continues without waiting for it.")]
    private partial void LogProcessExitWaitFailed(Exception exception, string name);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessShutdownFailed, Level = LogLevel.Error,
        Message = "Windows did not accept the restart (exit code of shutdown.exe: {ExitCode}).")]
    private partial void LogShutdownRejected(int? exitCode);
}
