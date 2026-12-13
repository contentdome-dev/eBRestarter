using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using eBRestarter.Application.Browsers.Ports.Outbound;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;
using eBRestarter.Application.Platform.Ports.Outbound;
using eBRestarter.Application.Settings.Ports.Outbound;

namespace eBRestarter.Infrastructure.Platform.Adapters.Outbound;

public sealed partial class AdapterWindowsStartupRepository : IOutboundPortAutoStartRepository, IOutboundPortBrowserConfigRepository
{
    private const string AccessDeniedEdgePolicyExceptionMessage = "Access denied when changing registry settings. Please run as Administrator.";
    private const string AccessDeniedPasswordLessExceptionMessage = "Access denied when changing PasswordLess settings. Please run as Administrator.";
    private const int ActiveDwordValue = 1;
    private const string ActiveStateText = "Active";
    private const string ApplicationAutostartKey = "eBRestarter";
    private const string AutoLogonSettingLogMessage = "AutoLogon setting set to {State} (RegValue: {Value}).";
    private const string AutostartCreatedLogMessage = "Autostart entry for 'eBRestarter' successfully created.";
    private const string AutostartRemovedLogMessage = "Autostart entry for 'eBRestarter' removed.";
    private const string CouldNotReadEdgePolicyLogMessage = "Could not read Edge Startup Boost status.";
    private const string DevicePasswordLessBuildVersionValueName = "DevicePasswordLessBuildVersion";
    private const int DisabledDwordValue = 0;
    private const string EdgeStartupBoostEnabledValueName = "StartupBoostEnabled";
    private const string EdgeStartupBoostLogMessage = "Edge Startup Boost set to {State} (Value: {Value}).";
    private const string ErrorCheckingAutostartStatusLogMessage = "Error while checking autostart status.";
    private const string ErrorRemovingAutostartLogMessage = "Error removing autostart from registry.";
    private const string ErrorRetrievingAutostartEntriesLogMessage = "Error retrieving autostart entries.";
    private const string ErrorSettingAutostartLogMessage = "Error setting autostart in registry.";
    private const string FailedEdgePolicyExceptionMessage = "Failed to set Edge Startup Boost policy.";
    private const string FailedPasswordLessExceptionMessage = "Failed to configure PasswordLess AutoLogon registry setting.";
    private const int InactiveDwordValue = 2;
    private const string InactiveStateText = "Inactive";
    private const string RegistryPathEdgePolicies = @"SOFTWARE\Policies\Microsoft\Edge";
    private const string RegistryPathPasswordLess = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\PasswordLess\Device";
    private const string RegistryPathRun = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string RegistryPathStartupApproved = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const byte StartupApprovedDisabledFlag = 0x01;

    private readonly ILogger<AdapterWindowsStartupRepository> _logger;
    private readonly IOutboundPortProcessInfoProvider _processInfo;
    private readonly IOutboundPortSystemConfigurationRepository _registry;


    public AdapterWindowsStartupRepository(
        ILogger<AdapterWindowsStartupRepository> logger,
        IOutboundPortProcessInfoProvider processInfo,
        IOutboundPortSystemConfigurationRepository registry)
    {
        _logger = logger;
        _processInfo = processInfo;
        _registry = registry;
    }


    public void DisableAutoStart()
    {
        try
        {
            _registry.DeleteUserValue(RegistryPathRun, ApplicationAutostartKey);
            LogAutostartRemoved();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(ErrorRemovingAutostartLogMessage, exception);
        }
    }

    public Task DisableAutoStartAsync()
    {
        DisableAutoStart();
        return Task.CompletedTask;
    }

    public void EnableAutoStart()
    {
        try
        {
            string exePath = _processInfo.GetCurrentExecutablePath();
            _registry.SetUserValue(RegistryPathRun, ApplicationAutostartKey, $"\"{exePath}\"");
            LogAutostartCreated();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(ErrorSettingAutostartLogMessage, exception);
        }
    }

    public Task EnableAutoStartAsync()
    {
        EnableAutoStart();
        return Task.CompletedTask;
    }

    public Task<bool> IsAutoStartEnabledAsync()
    {
        try
        {
            Dictionary<string, object> entries = RetrieveStartupEntries();

            bool isEnabled = entries.TryGetValue(ApplicationAutostartKey, out object? command)
                && NamesCurrentExecutable(command)
                && !IsSwitchedOffInTaskManager();

            return Task.FromResult(isEnabled);
        }
        catch (Exception exception)
        {
            LogAutoStartStatusReadFailed(exception, ErrorCheckingAutostartStatusLogMessage);
            return Task.FromResult(false);
        }
    }

    // An entry of a moved or older eBRestarter would start another program file, or none at all.
    private bool NamesCurrentExecutable(object? command)
    {
        string? path = (command as string)?.Trim().Trim('"');

        return path is not null && string.Equals(path, _processInfo.GetCurrentExecutablePath(), StringComparison.OrdinalIgnoreCase);
    }

    // The Task Manager keeps the entry and marks it as switched off in the first byte of this value.
    private bool IsSwitchedOffInTaskManager()
    {
        object? rawState = _registry.GetUserValue(RegistryPathStartupApproved, ApplicationAutostartKey);
        if (rawState is not byte[] { Length: > 0 } state)
        {
            return false;
        }

        return (state[0] & StartupApprovedDisabledFlag) != 0;
    }

    public bool IsBrowserStartupBoostEnabled()
    {
        try
        {
            object? value = _registry.GetSystemValue(RegistryPathEdgePolicies, EdgeStartupBoostEnabledValueName);

            if (value is ActiveDwordValue)
            {
                return true;
            }

            if (value is DisabledDwordValue)
            {
                return false;
            }
        }
        catch (Exception exception)
        {
            LogCouldNotReadEdgePolicy(exception);
        }

        return true;
    }

    public Dictionary<string, object> RetrieveStartupEntries()
    {
        try
        {
            return _registry.GetUserValues(RegistryPathRun);
        }
        catch (Exception exception)
        {
            LogAutoStartStatusReadFailed(exception, ErrorRetrievingAutostartEntriesLogMessage);
            return [];
        }
    }

    public void SetAutoLogon(bool enable)
    {
        try
        {
            int dwordValue = enable ? DisabledDwordValue : InactiveDwordValue;
            _registry.SetSystemValue(RegistryPathPasswordLess, DevicePasswordLessBuildVersionValueName, dwordValue);

            if (_logger.IsEnabled(LogLevel.Information))
            {
                LogAutoLogonSettingChanged(enable ? ActiveStateText : InactiveStateText, dwordValue);
            }
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new UnauthorizedAccessException(AccessDeniedPasswordLessExceptionMessage, exception);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(FailedPasswordLessExceptionMessage, exception);
        }
    }

    public void SetBrowserStartupBoost(bool enable)
    {
        try
        {
            int dwordValue = enable ? ActiveDwordValue : DisabledDwordValue;

            _registry.SetSystemValue(RegistryPathEdgePolicies, EdgeStartupBoostEnabledValueName, dwordValue);

            if (_logger.IsEnabled(LogLevel.Information))
            {
                LogEdgeStartupBoostChanged(enable ? ActiveStateText : InactiveStateText, dwordValue);
            }
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new UnauthorizedAccessException(AccessDeniedEdgePolicyExceptionMessage, exception);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(FailedEdgePolicyExceptionMessage, exception);
        }
    }

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.AutoStartDisabled, Level = LogLevel.Information, Message = AutostartRemovedLogMessage)]
    private partial void LogAutostartRemoved();

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.AutoStartEnabled, Level = LogLevel.Information, Message = AutostartCreatedLogMessage)]
    private partial void LogAutostartCreated();

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.EdgeStartupBoostReadFailed, Level = LogLevel.Warning, Message = CouldNotReadEdgePolicyLogMessage)]
    private partial void LogCouldNotReadEdgePolicy(Exception exception);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.AutoStartStatusReadFailed, Level = LogLevel.Error, Message = "{Reason}")]
    private partial void LogAutoStartStatusReadFailed(Exception exception, string reason);

    [LoggerMessage(EventId = LogEventIds.Security.PasswordlessModeChanged, Level = LogLevel.Information, Message = AutoLogonSettingLogMessage, SkipEnabledCheck = true)]
    private partial void LogAutoLogonSettingChanged(string state, int value);

    [LoggerMessage(EventId = LogEventIds.OperatingSystem.EdgeStartupBoostChanged, Level = LogLevel.Information, Message = EdgeStartupBoostLogMessage, SkipEnabledCheck = true)]
    private partial void LogEdgeStartupBoostChanged(string state, int value);
}
