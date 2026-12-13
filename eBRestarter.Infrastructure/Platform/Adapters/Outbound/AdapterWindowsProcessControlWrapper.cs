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
using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Infrastructure.Platform.BehavioralComponents.Wrappers;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

[SupportedOSPlatform("windows")]
public sealed partial class AdapterWindowsProcessControlWrapper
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

    private readonly ILogger<AdapterWindowsProcessControlWrapper> _logger;
    private readonly IProcessWrapper _processWrapper;

    private static readonly CompositeFormat MsiInstallArgumentsCompositeFormat = CompositeFormat.Parse(MsiInstallArgumentsPattern);

    public AdapterWindowsProcessControlWrapper(
        ILogger<AdapterWindowsProcessControlWrapper> logger,
        IProcessWrapper processWrapper)
    {
        _logger = logger;
        _processWrapper = processWrapper;
    }


    public async Task CloseAllOpenProgramsAsync(int timeoutMilliseconds)
    {
        IProcess[] processes = _processWrapper.GetProcesses();

        List<Task> pendingTasks = [];
        List<IProcess> processesToDispose = [];

        using Process currentProcess = Process.GetCurrentProcess();
        string currentProcessName = currentProcess.ProcessName;

        foreach (IProcess process in processes)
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

            string windowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string explorerPath = Path.Combine(windowsFolder, ExplorerExeFileName);

            _processWrapper.Start(new ProcessStartInfo
            {
                FileName = explorerPath,
                Arguments = args,
                UseShellExecute = true
            });

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogExplorerOpened(folderPath);
            }
        }
        catch (Exception exception)
        {
            LogExplorerOpenFailed(exception, folderPath);
        }
    }

    public bool OpenUrlInBrowser(string exeFilePath, string arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exeFilePath);

        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = exeFilePath,
                Arguments = arguments,
                UseShellExecute = true
            };

            _processWrapper.Start(startInfo);

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                string details = $"Executable started: {exeFilePath} with arguments: {LogRedaction.MaskUrlUserSegment(arguments)}";
                LogProcessStarted(details);
            }

            return true;
        }
        catch (Exception exception)
        {
            LogProcessStartFailed(exception, exeFilePath);

            return false;
        }
    }

    public void RunInstaller(string installerPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installerPath);

        string systemFolder = Environment.GetFolderPath(Environment.SpecialFolder.System);
        string msiExecPath = Path.Combine(systemFolder, MsiExecExeFileName);

        ProcessStartInfo startInfo = new()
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
            using IProcess? process = _processWrapper.Start(startInfo);

            if (process is null)
            {
                if (_logger.IsEnabled(LogLevel.Warning))
                {
                    string details = $"MSI process could not be started (null): {installerPath}";
                    LogProcessNotStarted(details);
                }

                return;
            }

            string error = process.StandardError.ReadToEnd();
            string output = process.StandardOutput.ReadToEnd();

            process.WaitForExit();

            if (!string.IsNullOrWhiteSpace(error) && _logger.IsEnabled(LogLevel.Warning))
            {
                LogInstallerOutputReceived(LogLevel.Warning, "error output", error);
            }

            if (!string.IsNullOrWhiteSpace(output) && _logger.IsEnabled(LogLevel.Debug))
            {
                LogInstallerOutputReceived(LogLevel.Debug, "output", output);
            }
        }
        catch (Exception exception)
        {
            LogInstallerStartFailed(exception, installerPath);
        }
    }

    public bool ShutdownComputer()
    {
        try
        {
            LogProcessShutdownRequested();

            string systemFolder = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string shutdownPath = Path.Combine(systemFolder, ShutdownExeFileName);

            using IProcess? process = _processWrapper.Start(new ProcessStartInfo(shutdownPath, ShutdownRebootForceArguments) { UseShellExecute = true });

            // shutdown.exe ends at once; its exit code tells whether Windows accepted the restart.
            int? exitCode = null;

            if (process is not null && process.WaitForExit(ShutdownCommandTimeoutMilliseconds))
            {
                exitCode = process.ExitCode;
            }

            if (exitCode == 0)
            {
                return true;
            }

            LogProcessShutdownFailed(null, $"Windows did not accept the restart (exit code of shutdown.exe: {exitCode}).");

            return false;
        }
        catch (Exception exception)
        {
            LogProcessShutdownFailed(exception, "Error attempting to shut down the computer.");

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
                string details = $"Executable started: {exeFilePath}";
                LogProcessStarted(details);
            }
        }
        catch (Exception exception)
        {
            LogProcessStartFailed(exception, exeFilePath);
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
            ProcessStartInfo startInfo = new()
            {
                FileName = exeFilePath,
                UseShellExecute = true
            };

            using IProcess? process = _processWrapper.Start(startInfo);

            if (process is not null)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    string details = $"Executable started and waiting for termination: {exeFilePath}";
                    LogProcessStarted(details);
                }

                await process.WaitForExitAsync().ConfigureAwait(false);

                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    LogProcessTerminated(process.ExitCode, exeFilePath);
                }

                return process.ExitCode;
            }

            if (_logger.IsEnabled(LogLevel.Warning))
            {
                string details = $"Process could not be started (received null): {exeFilePath}";
                LogProcessNotStarted(details);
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
            LogProcessCloseActivity(LogLevel.Error, exception, $"Error sending WM_CLOSE to process {process.ProcessName}");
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
            string details = $"Waiting for the closure of {pendingTasks.Count} programs (Timeout: {timeoutMilliseconds}ms)...";
            LogProcessCloseActivity(LogLevel.Debug, null, details);
        }

        try
        {
            await Task.WhenAll(pendingTasks).WaitAsync(TimeSpan.FromMilliseconds(timeoutMilliseconds)).ConfigureAwait(false);

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                LogProcessesClosedGracefully();
            }
        }
        catch (TimeoutException exception)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                LogProcessCloseTimeout(exception);
            }
        }
        finally
        {
            foreach (IProcess process in processesToDispose)
            {
                process.Dispose();
            }
        }
    }

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ExplorerOpened, Level = LogLevel.Debug, Message = "Explorer opened in: {Path}", SkipEnabledCheck = true)]
    private partial void LogExplorerOpened(string path);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ExplorerOpenFailed, Level = LogLevel.Error, Message = "Error opening Explorer: {Path}")]
    private partial void LogExplorerOpenFailed(Exception exception, string path);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessStarted, Level = LogLevel.Debug, Message = "{Details}", SkipEnabledCheck = true)]
    private partial void LogProcessStarted(string details);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessStartFailed, Level = LogLevel.Error, Message = "Error starting the EXE: {Path}")]
    private partial void LogProcessStartFailed(Exception exception, string path);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.InstallerNotStarted, Level = LogLevel.Warning, Message = "{Details}", SkipEnabledCheck = true)]
    private partial void LogProcessNotStarted(string details);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.InstallerOutputReceived, Message = "MSI Installer {Kind}: {Output}", SkipEnabledCheck = true)]
    private partial void LogInstallerOutputReceived(LogLevel level, string kind, string output);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.InstallerStartFailed, Level = LogLevel.Error, Message = "Error starting the MSI installer: {Path}")]
    private partial void LogInstallerStartFailed(Exception exception, string path);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessShutdownRequested, Level = LogLevel.Information, Message = "Shutting down computer (Restart)...")]
    private partial void LogProcessShutdownRequested();

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessShutdownFailed, Level = LogLevel.Error, Message = "{Details}")]
    private partial void LogProcessShutdownFailed(Exception? exception, string details);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessTerminated, Level = LogLevel.Debug, Message = "Executable was terminated with exit code {ExitCode}: {Path}", SkipEnabledCheck = true)]
    private partial void LogProcessTerminated(int exitCode, string path);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessCloseRequestFailed, Message = "{Details}")]
    private partial void LogProcessCloseActivity(LogLevel level, Exception? exception, string details);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessesClosedGracefully, Level = LogLevel.Debug, Message = "All programs were successfully closed gracefully.", SkipEnabledCheck = true)]
    private partial void LogProcessesClosedGracefully();

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessCloseTimeout, Level = LogLevel.Warning, Message = "Timeout reached while waiting for programs to terminate.", SkipEnabledCheck = true)]
    private partial void LogProcessCloseTimeout(Exception exception);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.ProcessExitWaitFailed, Level = LogLevel.Warning,
        Message = "Could not wait for {Name} to close; the restart continues without waiting for it.")]
    private partial void LogProcessExitWaitFailed(Exception exception, string name);
}
